namespace LS.Application.Features.IAM.Users.Contracts.Interfaces;

/// <summary>
/// IAM-owned reads of what staff may do now, from their roles and direct grants. Read live, like the authority of each
/// request, so a revoked permission or a deactivated account counts at once.
/// </summary>
public interface IStaffPermissions
{
    /// <summary>False for an account that is unknown, deactivated, unconfirmed or in another workspace.</summary>
    Task<bool> HasPermissionAsync(string userId, string permissionKey, CancellationToken cancellationToken);

    /// <summary>
    /// The staff accounts of the current workspace that can sign in and hold at least one of these permissions, each with
    /// those it holds.
    /// </summary>
    Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> GetHoldersAsync(
        IReadOnlyCollection<string> permissionKeys, CancellationToken cancellationToken);
}
