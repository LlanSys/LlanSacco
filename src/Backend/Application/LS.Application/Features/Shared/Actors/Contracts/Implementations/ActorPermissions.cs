using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;

namespace LS.Application.Features.Shared.Actors.Contracts.Implementations;

public sealed class ActorPermissions(IStaffPermissions staff) : IActorPermissions
{
    public Task<bool> HasPermissionAsync(string actorId, string permissionKey, CancellationToken cancellationToken) =>
        staff.HasPermissionAsync(actorId, permissionKey, cancellationToken);

    public Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> GetHoldersAsync(
        IReadOnlyCollection<string> permissionKeys, CancellationToken cancellationToken) =>
        staff.GetHoldersAsync(permissionKeys, cancellationToken);
}
