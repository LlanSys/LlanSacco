namespace LS.Domain.Features.IAM.Permissions.Contracts;

/// <summary>IAM's answer to "which permissions does the current workspace have?", for contexts that must not read IAM's data.</summary>
public interface IWorkspacePermissionDirectory
{
    Task<IReadOnlyList<WorkspacePermission>> ListAsync(CancellationToken cancellationToken);
}
