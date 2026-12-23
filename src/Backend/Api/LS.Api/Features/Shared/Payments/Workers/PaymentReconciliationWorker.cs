using LS.Api.Logging;
using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.SharedKernel.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LS.Api.Features.Shared.Payments.Workers;

/// <summary>
/// A background service that periodically checks for pending payments 
/// and queries the payment provider to reconcile their true status.
/// </summary>
public sealed class PaymentReconciliationWorker(
    IServiceProvider serviceProvider,
    TimeProvider timeProvider,
    ILogger<PaymentReconciliationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        PaymentLogDefinitions.LogPaymentReconciliationWorkerStarted(logger);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReconcilePendingPaymentsAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                PaymentLogDefinitions.LogPaymentReconciliationWorkerError(logger, ex);
            }

            // Wait 5 minutes before sweeping again
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken).ConfigureAwait(false);
        }

        PaymentLogDefinitions.LogPaymentReconciliationWorkerStopping(logger);
    }

    /// <summary>
    /// Sweeps each Active workspace on this deployment stamp in a scope of its own, so every workspace's payments are read
    /// from its own database with its own PayBill. One workspace's failure does not stop the others.
    /// </summary>
    internal async Task ReconcilePendingPaymentsAsync(CancellationToken cancellationToken)
    {
        foreach (var workspaceId in await ListWorkspacesAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                await ReconcileWorkspaceAsync(workspaceId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                PaymentLogDefinitions.LogWorkspaceReconciliationFailed(logger, workspaceId, ex);
            }
        }
    }

    private async Task<List<Guid>> ListWorkspacesAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IControlPlaneUnitOfWork>();
        var hostId = scope.ServiceProvider.GetRequiredService<IOptions<LS.Infrastructure.Configuration.OrgSettings>>().Value.DefaultTenantId;
        var host = await catalog.TenantRepository.FindByIdAsync(hostId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The host tenant is missing from the catalog.");

        return await catalog.TenantRepository.ListAsync(
            query => query
                .Where(tenant => tenant.Status == TenantStatus.Active && tenant.DeploymentStampId == host.DeploymentStampId)
                .OrderBy(tenant => tenant.Id)
                .Select(tenant => tenant.Id),
            cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task ReconcileWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(workspaceId, ICurrentActorProvider.SystemActor);
        var sharedUnitOfWork = scope.ServiceProvider.GetRequiredService<ISharedUnitOfWork>();
        var paymentGateway = scope.ServiceProvider.GetRequiredService<IPaymentGateway>();

        // Payments still open after 5 minutes. An unconfirmed one can be asked about only once it has a provider reference.
        var threshold = timeProvider.GetUtcNow().AddMinutes(-5);

        // Sweeping pending records
        var pendingRecords = await sharedUnitOfWork.PaymentRecordRepository.ListAsync(
            q => q.Where(p => p.CreatedAt <= threshold
                && (p.Status == PaymentStatus.Initiated
                    || (p.Status == PaymentStatus.Unconfirmed && p.ProviderReference != null))).Take(50),
            cancellationToken)
            .ConfigureAwait(false);

        if (pendingRecords.Count == 0)
        {
            return;
        }

        PaymentLogDefinitions.LogFoundPendingPayments(logger, pendingRecords.Count);

        foreach (var record in pendingRecords)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(record.ProviderReference))
                {
                    // The API stopped while asking. Left as it is, it would take a place in every sweep.
                    if (await MarkUnconfirmedAsync(sharedUnitOfWork, record.Id, cancellationToken).ConfigureAwait(false))
                    {
                        PaymentLogDefinitions.LogPaymentUnconfirmed(logger, record.Id);
                    }

                    continue;
                }

                var gatewayResponse = await paymentGateway.GetStatusAsync(record.ProviderReference, record.Provider, cancellationToken).ConfigureAwait(false);

                if (gatewayResponse.IsSuccess && gatewayResponse.Data != null && !string.IsNullOrWhiteSpace(gatewayResponse.Data.Status))
                {
                    // Map provider status to standard enum safely
                    PaymentStatus parsedStatus;

                    if (Enum.TryParse<PaymentStatus>(gatewayResponse.Data.Status, true, out var parsed))
                    {
                        parsedStatus = parsed;
                    }
                    else if (gatewayResponse.Data.Status.Equals("unpaid", StringComparison.OrdinalIgnoreCase))
                    {
                        parsedStatus = PaymentStatus.Pending;
                    }
                    else if (gatewayResponse.Data.Status.Equals("paid", StringComparison.OrdinalIgnoreCase))
                    {
                        parsedStatus = PaymentStatus.Success;
                    }
                    else
                    {
                        PaymentLogDefinitions.LogUnknownPaymentStatus(logger, gatewayResponse.Data.Status, record.Provider);
                        continue;
                    }

                    if (parsedStatus is PaymentStatus.Success or PaymentStatus.Failed or PaymentStatus.Cancelled
                        && await SaveStatusAsync(sharedUnitOfWork, record.Id, parsedStatus, cancellationToken).ConfigureAwait(false))
                    {
                        PaymentLogDefinitions.LogReconcilingPaymentStatus(logger, record.Id, parsedStatus.ToString());
                    }
                }
            }
            catch (Exception ex)
            {
                PaymentLogDefinitions.LogPaymentReconciliationFailed(logger, record.Id, record.Provider, ex);
            }
        }
    }

    /// <summary>
    /// Saves one payment on its own, so a payment that cannot be saved does not hold back the others. It is read again
    /// because a callback may have settled it while the provider was being asked.
    /// </summary>
    private static Task<bool> SaveStatusAsync(
        ISharedUnitOfWork sharedUnitOfWork, Guid paymentId, PaymentStatus status, CancellationToken cancellationToken) =>
        sharedUnitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var payment = await sharedUnitOfWork.PaymentRecordRepository.FindByIdAsync(paymentId, cancellationToken).ConfigureAwait(false);
                return payment is not null && payment.UpdateStatus(status, statusMessage: "Reconciled from background gateway check");
            },
            cancellationToken: cancellationToken);

    /// <summary>Read again, because the provider's answer or report may have been saved meanwhile.</summary>
    private static Task<bool> MarkUnconfirmedAsync(
        ISharedUnitOfWork sharedUnitOfWork, Guid paymentId, CancellationToken cancellationToken) =>
        sharedUnitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var payment = await sharedUnitOfWork.PaymentRecordRepository.FindByIdAsync(paymentId, cancellationToken).ConfigureAwait(false);
                return payment is { Status: PaymentStatus.Initiated, ProviderReference: null }
                    && payment.UpdateStatus(PaymentStatus.Unconfirmed, statusMessage: "The provider's answer was never received.");
            },
            cancellationToken: cancellationToken);
}
