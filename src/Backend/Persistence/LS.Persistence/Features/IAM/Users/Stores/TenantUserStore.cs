using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using LS.Domain.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.IAM.DataContext;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LS.Persistence.Features.IAM.Users.Stores;

/// <summary>
/// Admits accounts into a workspace. Every account created, renamed or restored goes through one per-workspace lock,
/// so two requests cannot both take the last seat or the same username or email. Ported from StarterTemplate.
/// </summary>
/// <remarks>
/// <para>Usernames and emails are unique within a workspace (<c>DuplicateTenantIdentity</c>); the same person can hold
/// accounts in different SACCOs.</para>
/// <para>A seat is a staff account: one that is not deleted and is not a member's portal account (no
/// <see cref="AppUser.MemberId"/>). The workspace's <c>MaxUsers</c> limits seats (<c>TenantAccountLimitReached</c>);
/// 0 means no limit. Members' portal accounts never count, because a SACCO's membership is far larger than its
/// staff.</para>
/// </remarks>
public sealed class TenantUserStore(
    IamDBContext context,
    ITenantAccountLimits limits,
    IdentityErrorDescriber errors) : UserStore<AppUser, AppRole, IamDBContext, string>(context, errors)
{
    public const string DuplicateTenantIdentity = nameof(DuplicateTenantIdentity);
    public const string TenantAccountLimitReached = nameof(TenantAccountLimitReached);
    public const string TenantUnavailable = nameof(TenantUnavailable);

    public override Task<IdentityResult> CreateAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        return MutateAsync(user, true, cancellationToken);
    }

    public override Task<IdentityResult> UpdateAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        return MutateAsync(user, false, cancellationToken);
    }

    /// <summary>A staff account takes a seat; a deleted account or a member's portal account does not.</summary>
    public static bool TakesSeat(bool isDeleted, Guid? memberId)
    {
        return !isDeleted && memberId is null;
    }

    private async Task<IdentityResult> MutateAsync(AppUser user, bool creating, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (user.TenantId == Guid.Empty || user.TenantId != context.CurrentTenantId)
        {
            return Rejected(TenantUnavailable, "The account workspace could not be validated.");
        }

        var persisted = creating ? null : await context.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(account => account.Id == user.Id)
            .Select(account => new
            {
                account.TenantId,
                account.IsDeleted,
                account.MemberId,
                account.NormalizedUserName,
                account.NormalizedEmail
            })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        if (!creating && (persisted is null || persisted.TenantId != user.TenantId))
        {
            return Rejected(TenantUnavailable, "The account workspace could not be validated.");
        }

        var takesSeat = TakesSeat(user.IsDeleted, user.MemberId);
        var claimingSeat = takesSeat && (creating || !TakesSeat(persisted!.IsDeleted, persisted.MemberId));

        var identityChanged = creating
            || !string.Equals(persisted!.NormalizedUserName, user.NormalizedUserName, StringComparison.Ordinal)
            || !string.Equals(persisted.NormalizedEmail, user.NormalizedEmail, StringComparison.Ordinal);

        if (!identityChanged && !claimingSeat)
        {
            return await base.UpdateAsync(user, cancellationToken).ConfigureAwait(false);
        }

        async Task<IdentityResult> WriteAsync()
        {
            IDbContextTransaction? owned = null;

            try
            {
                if (context.Database.CurrentTransaction is null && context.Database.IsRelational())
                {
                    owned = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                }

                await LockTenantAsync(user.TenantId, cancellationToken).ConfigureAwait(false);

                if (await context.Users.IgnoreQueryFilters().AsNoTracking().AnyAsync(account => account.TenantId == user.TenantId
                    && account.Id != user.Id && (account.NormalizedUserName == user.NormalizedUserName
                        || (user.NormalizedEmail != null && account.NormalizedEmail == user.NormalizedEmail)), cancellationToken)
                    .ConfigureAwait(false))
                {
                    return Rejected(DuplicateTenantIdentity, "An account with these details already exists in this workspace.");
                }

                if (claimingSeat)
                {
                    var limit = await limits.GetLimitAsync(user.TenantId, cancellationToken).ConfigureAwait(false);

                    if (!limit.HasValue)
                    {
                        return Rejected(TenantUnavailable, "The account workspace could not be validated.");
                    }

                    if (limit.Value > 0 && await context.Users.IgnoreQueryFilters()
                        .CountAsync(account => account.TenantId == user.TenantId && !account.IsDeleted
                            && account.MemberId == null && account.Id != user.Id, cancellationToken)
                        .ConfigureAwait(false) >= limit.Value)
                    {
                        return Rejected(TenantAccountLimitReached, "This workspace has reached its user limit.");
                    }
                }

                var result = creating
                    ? await base.CreateAsync(user, cancellationToken).ConfigureAwait(false)
                    : await base.UpdateAsync(user, cancellationToken).ConfigureAwait(false);

                if (result.Succeeded && owned is not null)
                {
                    await owned.CommitAsync(cancellationToken).ConfigureAwait(false);
                }

                return result;
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Translate expected uniqueness races without leaking provider details.
                return Rejected(DuplicateTenantIdentity, "An account with these details already exists in this workspace.");
            }
            finally
            {
                if (owned is not null)
                {
                    await owned.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        if (context.Database.CurrentTransaction is not null || !context.Database.IsRelational())
        {
            return await WriteAsync().ConfigureAwait(false);
        }

        return await context.Database.CreateExecutionStrategy().ExecuteAsync(WriteAsync).ConfigureAwait(false);
    }

    private async Task LockTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (context.Database.IsNpgsql())
        {
            var resource = $"LS:IAM:AccountAdmission:{tenantId:N}";
            var key = BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(resource)));
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        // Test providers without transactions (InMemory, SQLite) cannot lock; production is PostgreSQL only.
        if (!context.Database.IsRelational() || string.Equals(context.Database.ProviderName,
            "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal))
        {
            return;
        }

        throw new InvalidOperationException("Account admission requires PostgreSQL.");
    }

    private static IdentityResult Rejected(string code, string message)
    {
        return IdentityResult.Failed(new IdentityError { Code = code, Description = message });
    }
}
