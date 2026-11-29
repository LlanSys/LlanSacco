using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.ControlPlane.Provisioning;

/// <summary>
/// Marks isolated-stamp provisioning attempts failed once their deadline passes without a report, and fails
/// tenants left in Provisioning without a tracked attempt (for example, rows from before attempts were tracked).
/// A failed attempt can then be investigated and retried; a late report is rejected.
/// </summary>
internal sealed partial class ProvisioningTimeoutWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<ProvisioningTimeoutWorker> logger) : BackgroundService
{
    internal static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        // Disposing the timer ends an idle wait without throwing during shutdown.
        using var stopTimer = stoppingToken.Register(timer.Dispose);

        while (await timer.WaitForNextTickAsync().ConfigureAwait(false)
            && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (DbUpdateConcurrencyException)
            {
                LogChanged(logger);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogSweepFailed(logger, exception);
            }
        }
    }

    internal async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var unit = scope.ServiceProvider.GetRequiredService<IControlPlaneUnitOfWork>();
        var now = clock.GetUtcNow();
        var expired = await unit.TenantRepository.FindAll().AsTracking()
            .Where(tenant => tenant.Status == TenantStatus.Provisioning
                && (tenant.ProvisioningOperationId == null || tenant.ProvisioningDeadline <= now))
            .OrderBy(tenant => tenant.ProvisioningDeadline)
            .Take(BatchSize)
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);

        foreach (var tenant in expired)
        {
            tenant.MarkAsProvisioningFailed();
            tenant.UpdatedAt = now;
            LogTimedOut(logger, tenant.Id, tenant.ProvisioningOperationId);
        }

        if (expired.Length > 0)
        {
            await unit.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }

        return expired.Length;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Provisioning attempt {OperationId} for tenant {TenantId} timed out.")]
    private static partial void LogTimedOut(ILogger logger, Guid tenantId, Guid? operationId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A provisioning attempt completed during timeout processing.")]
    private static partial void LogChanged(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Provisioning timeout processing failed.")]
    private static partial void LogSweepFailed(ILogger logger, Exception exception);
}
