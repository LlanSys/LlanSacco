namespace LS.Application.Features.Shared.Actors.Contracts.Interfaces;

/// <summary>
/// What the people of the current workspace may do now, for features that may not depend on IAM, such as Accounting. Use it
/// when a rule depends on more than the permission an endpoint already asks for.
/// </summary>
public interface IActorPermissions
{
    Task<bool> HasPermissionAsync(string actorId, string permissionKey, CancellationToken cancellationToken);

    /// <summary>The active staff who hold at least one of these permissions, each with those they hold.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> GetHoldersAsync(
        IReadOnlyCollection<string> permissionKeys, CancellationToken cancellationToken);
}
