using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.IAM.Users.Contracts.Repositories;

public interface IPasskeyChallengeRepository : IRepository<PasskeyChallenge>
{
    /// <summary>Adds the challenge in place of an earlier one with its key, and purges the workspace's long-expired ones.</summary>
    Task ReplaceAsync(PasskeyChallenge challenge, DateTime utcNow, CancellationToken cancellationToken);

    /// <summary>
    /// Takes the challenge's options, spending it whatever happens next. Of several callers only one gets them; null
    /// when there is none, it has expired or another caller took it.
    /// </summary>
    Task<string?> ConsumeAsync(string key, DateTime utcNow, CancellationToken cancellationToken);
}
