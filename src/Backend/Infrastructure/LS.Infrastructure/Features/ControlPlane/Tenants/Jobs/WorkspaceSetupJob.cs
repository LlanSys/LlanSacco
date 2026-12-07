using Hangfire;
using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.ControlPlane.Tenants.Jobs;

/// <summary>
/// Runs every feature's <see cref="IWorkspaceSetup"/> for each active workspace on this stamp. Checking regularly covers
/// every way a workspace becomes active, and workspaces that were active before a setup existed.
/// </summary>
public sealed class WorkspaceSetupJob(
    IServiceScopeFactory scopeFactory,
    IBackgroundJobClient jobs,
    IOptions<OrgSettings> options)
{
    public async Task ScheduleAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IControlPlaneUnitOfWork>();
        var host = await catalog.TenantRepository.FindByIdAsync(options.Value.DefaultTenantId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The host tenant is missing from the tenant catalog.");

        var tenantIds = await catalog.TenantRepository.ListAsync(
            q => q
                .Where(tenant => tenant.DeploymentStampId == host.DeploymentStampId && tenant.Status == TenantStatus.Active)
                .OrderBy(tenant => tenant.Id)
                .Select(tenant => tenant.Id),
            cancellationToken)
            .ConfigureAwait(false);

        foreach (var tenantId in tenantIds)
        {
            // One job per workspace, so a failure in one does not hold up the others.
            jobs.Enqueue<WorkspaceSetupJob>(job => job.RunAsync(tenantId, CancellationToken.None));
        }
    }

    public async Task RunAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(tenantId, ICurrentActorProvider.SystemActor);

        foreach (var setup in scope.ServiceProvider.GetServices<IWorkspaceSetup>())
        {
            await setup.EnsureAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
