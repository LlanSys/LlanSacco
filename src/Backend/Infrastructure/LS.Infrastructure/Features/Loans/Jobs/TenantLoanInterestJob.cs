using Hangfire;
using LS.Application.Features.Loans.LoanAccounts.Commands;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.Loans.Jobs;

/// <summary>Charges each active workspace's loan instalments on the day they fall due.</summary>
public sealed class TenantLoanInterestJob(IServiceScopeFactory scopeFactory, IBackgroundJobClient jobs, IOptions<OrgSettings> options)
{
    public async Task ScheduleAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IControlPlaneUnitOfWork>();
        var stamp = await FindStampAsync(catalog, cancellationToken).ConfigureAwait(false);
        var tenantIds = await catalog.TenantRepository.ListAsync(
            q => q.Where(tenant => tenant.DeploymentStampId == stamp && tenant.Status == TenantStatus.Active)
                .OrderBy(tenant => tenant.Id)
                .Select(tenant => tenant.Id),
            cancellationToken)
            .ConfigureAwait(false);

        foreach (var tenantId in tenantIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            jobs.Enqueue<TenantLoanInterestJob>(job => job.RunAsync(tenantId, CancellationToken.None));
        }
    }

    public async Task RunAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IControlPlaneUnitOfWork>();
        var stamp = await FindStampAsync(catalog, cancellationToken).ConfigureAwait(false);
        var tenant = await catalog.TenantRepository.FindByIdAsync(tenantId, cancellationToken).ConfigureAwait(false);

        if (tenant is null || tenant.Status != TenantStatus.Active || tenant.DeploymentStampId != stamp)
        {
            return;
        }

        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(tenantId, ICurrentActorProvider.SystemActor);
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new ChargeLoanInterestCommand(), cancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Loan interest was not charged: {result.Error?.Message}");
        }
    }

    private async Task<Guid?> FindStampAsync(IControlPlaneUnitOfWork catalog, CancellationToken cancellationToken) =>
        (await catalog.TenantRepository.FindByIdAsync(options.Value.DefaultTenantId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The host tenant is missing from the tenant catalog."))
        .DeploymentStampId;
}
