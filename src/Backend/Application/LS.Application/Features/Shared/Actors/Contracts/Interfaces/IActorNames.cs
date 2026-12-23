namespace LS.Application.Features.Shared.Actors.Contracts.Interfaces;

/// <summary>
/// Names whoever acted on a record, for features that may not depend on IAM, such as Accounting.
/// </summary>
public interface IActorNames
{
    /// <summary>
    /// The name of each actor of the current workspace: "System" for the system itself, and the ID for an account the
    /// directory cannot name, so a history still says that someone specific acted.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>> GetAsync(IEnumerable<string?> actorIds, CancellationToken cancellationToken);
}
