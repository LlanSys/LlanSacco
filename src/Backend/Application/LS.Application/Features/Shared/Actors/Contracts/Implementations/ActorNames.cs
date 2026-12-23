using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Shared.Actors.Contracts.Implementations;

public sealed class ActorNames(IStaffUserDirectory staff) : IActorNames
{
    public async Task<IReadOnlyDictionary<string, string>> GetAsync(IEnumerable<string?> actorIds, CancellationToken cancellationToken)
    {
        string[] ids = [.. actorIds.OfType<string>().Distinct(StringComparer.Ordinal)];
        var names = await staff
            .GetNamesAsync([.. ids.Where(id => id != ICurrentActorProvider.SystemActor)], cancellationToken)
            .ConfigureAwait(false);

        return ids.ToDictionary(
            id => id,
            id => id == ICurrentActorProvider.SystemActor ? "System" : names.GetValueOrDefault(id, id),
            StringComparer.Ordinal);
    }
}
