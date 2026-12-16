using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Permissions.Contracts;

namespace LS.Infrastructure.Features.IAM.Authorization;

internal sealed class WorkspacePermissionDirectory(IIamUnitOfWork iam) : IWorkspacePermissionDirectory
{
    public async Task<IReadOnlyList<WorkspacePermission>> ListAsync(CancellationToken cancellationToken)
    {
        var permissions = await iam.PermissionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);
        return [.. permissions.Select(permission => new WorkspacePermission(permission.Key, permission.ModuleKey, permission.IsActive))];
    }
}
