using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

namespace LS.Application.Features.ControlPlane.Tenants.Contracts;

/// <summary>
/// Keeps each workspace's roles in step with the modules it can use: the setup-owned Tenant Administrator role, the job
/// roles of its modules' templates, and roles waiting for optional permissions. Ported from StarterTemplate.
/// </summary>
public interface IWorkspaceAdministratorAccess
{
    /// <summary>
    /// Creates the roles the workspace lacks and adds the missing permissions of its available modules. Does nothing when
    /// another deployment stamp owns the workspace. Only adds. Safe to repeat.
    /// </summary>
    Task GrantAvailableAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>The roles that could do more if the module were enabled now. Changes nothing.</summary>
    Task<ModuleAccessPreviewResponse> PreviewAsync(Guid tenantId, string moduleKey, CancellationToken cancellationToken);

    /// <summary>The active workspaces of this host with roles whose template was not applied, or has changed since.</summary>
    Task<IReadOnlyList<RoleTemplateReviewResponse>> ListTemplateReviewsAsync(CancellationToken cancellationToken);

    /// <summary>Repeats the grant for every active workspace this host owns.</summary>
    Task ReconcileAsync(CancellationToken cancellationToken);
}
