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

    public async Task<IReadOnlyList<RoleTemplateReviewResponse>> ListTemplateReviewsAsync(CancellationToken cancellationToken)
    {
        var reviews = new List<RoleTemplateReviewResponse>();

        foreach (var (tenantId, displayName) in await ListOwnedAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                var waiting = await roles.ListRolesToReviewAsync(tenantId, cancellationToken).ConfigureAwait(false);

                if (waiting.Count > 0)
                {
                    reviews.Add(new RoleTemplateReviewResponse(tenantId, displayName, waiting));
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // One unreachable workspace must not hide the others, nor look as if it had nothing to apply.
                LogReviewFailed(logger, tenantId, exception.GetType().Name);
                reviews.Add(new RoleTemplateReviewResponse(tenantId, displayName, [], IsChecked: false));
            }
        }

        return reviews;
    }

    public async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        foreach (var (tenantId, _) in await ListOwnedAsync(cancellationToken).ConfigureAwait(false))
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

    private async Task<IReadOnlyList<(Guid Id, string DisplayName)>> ListOwnedAsync(CancellationToken cancellationToken)
    {
        var hostStamp = hostSettings.Value.DeploymentStampId;
        var tenants = await plane.TenantRepository.ListAsync(
            query => query
                .Where(tenant => tenant.Status == TenantStatus.Active && (!hostStamp.HasValue || tenant.DeploymentStampId == hostStamp))
                .OrderBy(tenant => tenant.DisplayName)
                .ThenBy(tenant => tenant.Id)
                .Select(tenant => new { tenant.Id, tenant.DisplayName }),
            cancellationToken).ConfigureAwait(false);

        return [.. tenants.Select(tenant => (tenant.Id, tenant.DisplayName))];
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Workspace {TenantId} roles could not be read ({FailureType}).")]
    private static partial void LogReviewFailed(ILogger logger, Guid tenantId, string failureType);
}
