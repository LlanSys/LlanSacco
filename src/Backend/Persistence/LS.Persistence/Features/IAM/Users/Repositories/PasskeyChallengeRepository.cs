using LS.Domain.Features.IAM.Users.Contracts.Repositories;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.IAM.DataContext;
using Microsoft.EntityFrameworkCore;

namespace LS.Persistence.Features.IAM.Users.Repositories;

internal sealed class PasskeyChallengeRepository(IamDBContext context)
    : Repository<PasskeyChallenge>(context), IPasskeyChallengeRepository
{
    private const string Consumer = "passkey-ceremony";
    private static readonly TimeSpan Retention = TimeSpan.FromDays(1);

    public async Task ReplaceAsync(PasskeyChallenge challenge, DateTime utcNow, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(challenge);
        var tenantId = context.CurrentTenantId;

        await SpendAsync(
            context.PasskeyChallenges.Where(item => item.TenantId == tenantId && item.Key == challenge.Key),
            utcNow,
            cancellationToken)
            .ConfigureAwait(false);

        // Retention purge, including spent ones: anyone opening the sign-in page adds a challenge.
        var purgeBefore = utcNow - Retention;
        await context.PasskeyChallenges
            .IgnoreQueryFilters()
            .Where(item => item.TenantId == tenantId && item.ExpiresAtUtc < purgeBefore)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        await CreateAsync(challenge, cancellationToken).ConfigureAwait(false);
    }

    public async Task<string?> ConsumeAsync(string key, DateTime utcNow, CancellationToken cancellationToken)
    {
        var tenantId = context.CurrentTenantId;
        var challenge = await context.PasskeyChallenges
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.TenantId == tenantId && item.Key == key, cancellationToken)
            .ConfigureAwait(false);

        if (challenge is null)
        {
            return null;
        }

        // Of several callers only one updates the row. Failed and unreadable attempts also spend their challenge.
        var spent = await SpendAsync(
            context.PasskeyChallenges.Where(item => item.Id == challenge.Id && item.TenantId == tenantId && !item.IsDeleted),
            utcNow,
            cancellationToken)
            .ConfigureAwait(false);

        return spent == 1 && challenge.ExpiresAtUtc > utcNow ? challenge.OptionsJson : null;
    }

    private static Task<int> SpendAsync(
        IQueryable<PasskeyChallenge> challenges,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        DateTimeOffset? spentAt = new DateTimeOffset(utcNow, TimeSpan.Zero);
        return challenges.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(item => item.IsDeleted, true)
                .SetProperty(item => item.DeletedAt, spentAt)
                .SetProperty(item => item.DeletedBy, Consumer),
            cancellationToken);
    }
}
