namespace LS.Application.Features.IAM.Permissions;

/// <summary>
/// Keeps the Tenant Administrator role holding every permission of its workspace. Administrators have no bypass: they can
/// use, and hand out, only what their role holds.
/// </summary>
public interface IWorkspaceAdministratorGrants
{
    /// <summary>Adds the permission to the workspace's Tenant Administrator role. Saved with the current unit of work.</summary>
    Task AddAsync(string permissionKey, CancellationToken cancellationToken);
}
