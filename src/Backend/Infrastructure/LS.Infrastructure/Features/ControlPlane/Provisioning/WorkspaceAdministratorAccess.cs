using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.Provisioning;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.ControlPlane.Provisioning;

/// <summary>Decides which workspaces this host may change; <see cref="WorkspaceRoleGrants"/> changes their roles.</summary>
internal sealed partial class WorkspaceAdministratorAccess(
    IControlPlaneUnitOfWork plane,
    WorkspaceRoleGrants roles,
    IOptions<OrgSettings> hostSettings,
    ILogger<WorkspaceAdministratorAccess> logger) : IWorkspaceAdministratorAccess
{
    public async Task GrantAvailableAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (await IsOwnedAsync(tenantId, cancellationToken).ConfigureAwait(false))
        {
            await roles.GrantAsync(tenantId, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<ModuleAccessPreviewResponse> PreviewAsync(Guid tenantId, string moduleKey, CancellationToken cancellationToken)
    {
        return await IsOwnedAsync(tenantId, cancellationToken).ConfigureAwait(false)
            ? new ModuleAccessPreviewResponse(true, await roles.PreviewAsync(tenantId, moduleKey, cancellationToken).ConfigureAwait(false))
            : new ModuleAccessPreviewResponse(false, []);
    }

    public async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        var hostStamp = hostSettings.Value.DeploymentStampId;
        var tenantIds = await plane.TenantRepository.ListAsync(
            query => query
                .Where(tenant => tenant.Status == TenantStatus.Active && (!hostStamp.HasValue || tenant.DeploymentStampId == hostStamp))
                .OrderBy(tenant => tenant.Id)
                .Select(tenant => tenant.Id),
            cancellationToken).ConfigureAwait(false);

        foreach (var tenantId in tenantIds)
        {
            try
            {
                await GrantAvailableAsync(tenantId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // One unreachable workspace must not hold back the others; the next sweep retries it.
                LogGrantFailed(logger, tenantId, exception.GetType().Name);
            }
        }
    }

    private Task<bool> IsOwnedAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var hostStamp = hostSettings.Value.DeploymentStampId;
        return plane.TenantRepository.AnyAsync(
            tenant => tenant.Id == tenantId && tenant.Status == TenantStatus.Active
                && (!hostStamp.HasValue || tenant.DeploymentStampId == hostStamp),
            cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Workspace {TenantId} roles could not be reconciled ({FailureType}).")]
    private static partial void LogGrantFailed(ILogger logger, Guid tenantId, string failureType);
}
