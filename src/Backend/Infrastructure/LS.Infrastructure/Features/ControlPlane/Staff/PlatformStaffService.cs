using System.Security.Claims;
using System.Text.Json;
using LS.Application.Features.ControlPlane.Staff.Contracts;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.PlatformStaff.Entities;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Staff;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.ControlPlane.Staff;

/// <summary>
/// Platform staff are host-tenant users holding direct platform permissions (never through roles). Safeguards
/// ported from StarterTemplate: an operator can only grant or revoke permissions they hold, cannot change their own
/// platform access, and cannot remove the last active MFA-enrolled staff administrator. Every change is audited.
/// </summary>
internal sealed class PlatformStaffService(
    IamDBContext iam,
    UserManager<AppUser> users,
    IIamUnitOfWork unitOfWork,
    IamAccessActivator activator,
    ICurrentActorProvider actorProvider,
    IOptions<OrgSettings> orgSettings,
    TimeProvider clock) : IPlatformStaffService
{
    private const string PermissionClaim = "permission";
    private static readonly string[] PlatformKeys = [.. PlatformPermissions.All];

    private Guid HostTenant => orgSettings.Value.DefaultTenantId;

    public async Task<AppResponse<IReadOnlyList<PlatformStaffResponse>>> ListAsync(CancellationToken cancellationToken)
    {
        var grants = await StaffGrants().ToListAsync(cancellationToken).ConfigureAwait(false);
        var ids = grants.Select(grant => grant.UserId).Distinct().ToList();
        var accounts = await HostUsers().Where(user => ids.Contains(user.Id))
            .OrderBy(user => user.Email).ToListAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success<IReadOnlyList<PlatformStaffResponse>>(accounts
            .Select(user => Describe(user, grants.Where(grant => grant.UserId == user.Id).Select(grant => grant.ClaimValue!)))
            .ToList());
    }

    public async Task<AppResponse<IReadOnlyList<PlatformStaffChangeResponse>>> HistoryAsync(string userId, CancellationToken cancellationToken)
    {
        var host = HostTenant;
        var changes = await iam.PlatformStaffChanges.AsNoTracking()
            .Where(change => change.TenantId == host && change.UserId == userId)
            .OrderByDescending(change => change.OccurredAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success<IReadOnlyList<PlatformStaffChangeResponse>>(changes
            .Select(change => new PlatformStaffChangeResponse(change.Id, change.ActorId, change.Action, change.Reason,
                Parse(change.PreviousPermissionsJson), Parse(change.CurrentPermissionsJson), change.OccurredAt))
            .ToList());
    }

    public async Task<AppResponse<PlatformStaffResponse>> UpdateAsync(
        string userId, UpdatePlatformStaffRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = actorProvider.ActorId;
        if (string.Equals(actor, userId, StringComparison.Ordinal))
        {
            return AppResponses.Failure<PlatformStaffResponse>(AppError.Forbidden(
                "Ask another staff administrator to change your own platform access."));
        }

        var target = await HostUsers().SingleOrDefaultAsync(user => user.Id == userId, cancellationToken).ConfigureAwait(false);
        if (target is null)
        {
            return AppResponses.NotFound<PlatformStaffResponse>("Platform staff member not found.");
        }

        var requested = Normalize(request.Permissions);
        var previous = await PermissionsOf(userId, cancellationToken).ConfigureAwait(false);
        var denied = await DelegationFailureAsync(actor, previous, requested, cancellationToken).ConfigureAwait(false);
        if (denied is not null)
        {
            return denied;
        }

        if (previous.Contains(PlatformPermissions.ManagePlatformStaff) && !requested.Contains(PlatformPermissions.ManagePlatformStaff)
            && !await AnotherStaffAdministratorExistsAsync(userId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<PlatformStaffResponse>(AppError.Conflict(
                "Keep at least one other active, MFA-enrolled platform staff administrator."));
        }

        var saved = await unitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var result = await ReplacePermissionsAsync(target, previous, requested).ConfigureAwait(false);
                if (!result.Succeeded)
                {
                    return false;
                }

                iam.PlatformStaffChanges.Add(new PlatformStaffChange(HostTenant, userId, actor, "permissions_changed",
                    request.Reason.Trim(), Serialize(previous), Serialize(requested), clock.GetUtcNow()));
                await iam.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return true;
            },
            cancellationToken: cancellationToken,
            shouldCommit: ok => ok).ConfigureAwait(false);

        return saved
            ? AppResponses.Success(Describe(target, requested))
            : AppResponses.Failure<PlatformStaffResponse>("The platform access could not be saved. Refresh and try again.");
    }

    public async Task<AppResponse<PlatformStaffResponse>> InviteAsync(InvitePlatformStaffRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = actorProvider.ActorId;
        var requested = Normalize(request.Permissions);
        var denied = await DelegationFailureAsync(actor, new HashSet<string>(), requested, cancellationToken).ConfigureAwait(false);
        if (denied is not null)
        {
            return denied;
        }

        if (!activator.CanBuildActivationLinks)
        {
            return AppResponses.Failure<PlatformStaffResponse>(AppError.DependencyUnavailable(
                "IAM provisioning is not configured. Set EmailSettings:ClientBaseUrl so activation links can be sent."));
        }

        var email = request.Email.Trim();
        AppUser? user = null;
        var created = false;

        var saved = await unitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                created = false;
                user = await HostUsers().SingleOrDefaultAsync(account => account.NormalizedEmail == email.ToUpperInvariant(), cancellationToken)
                    .ConfigureAwait(false);
                if (user is { IsActive: true })
                {
                    return AppResponses.Failure<bool>(AppError.Conflict(
                        "This person already has active access. Change their platform permissions instead."));
                }

                if (user is null)
                {
                    user = AppUser.Create(HostTenant, null, email, request.FirstName.Trim(), request.LastName.Trim(), email, string.Empty, actor);
                    var createResult = await users.CreateAsync(user, IamAccessActivator.CreateUnusablePassword()).ConfigureAwait(false);
                    if (!createResult.Succeeded)
                    {
                        return AppResponses.Failure<bool>(AppError.BusinessRule(createResult.Errors.First().Description));
                    }

                    created = true;
                }

                var locked = await activator.LockPasswordForActivationAsync(user).ConfigureAwait(false);
                if (!locked.Succeeded)
                {
                    return AppResponses.Failure<bool>(AppError.BusinessRule(locked.Errors.First().Description));
                }

                user.GrantAccess(actor, []);
                user.EmailConfirmed = true;
                var updated = await users.UpdateAsync(user).ConfigureAwait(false);
                var previous = await PermissionsOf(user.Id, cancellationToken).ConfigureAwait(false);
                if (!updated.Succeeded || !(await ReplacePermissionsAsync(user, previous, requested).ConfigureAwait(false)).Succeeded)
                {
                    return AppResponses.Failure<bool>(AppError.BusinessRule("The staff account could not be saved."));
                }

                iam.PlatformStaffChanges.Add(new PlatformStaffChange(HostTenant, user.Id, actor, "invited",
                    request.Reason.Trim(), Serialize(previous), Serialize(requested), clock.GetUtcNow()));
                await iam.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return AppResponses.Success(true);
            },
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess).ConfigureAwait(false);

        if (!saved.IsSuccess)
        {
            return AppResponses.Failure<PlatformStaffResponse>(saved.Error ?? AppError.BusinessRule(saved.Message ?? "The invitation failed."));
        }

        var stamp = user!.ConcurrencyStamp;
        var sent = await activator.SendActivationEmailAsync(user, created, cancellationToken).ConfigureAwait(false);
        if (!sent.IsSuccess)
        {
            await activator.RollBackActivationAsync(user.Id, stamp, [], actor).ConfigureAwait(false);
            return AppResponses.Failure<PlatformStaffResponse>(AppError.DependencyUnavailable(
                "The invitation email could not be sent, so the account was not activated. Check email settings and try again."));
        }

        return AppResponses.Success(Describe(user, requested));
    }

    // An operator may only grant or revoke platform permissions they hold themselves.
    private async Task<AppResponse<PlatformStaffResponse>?> DelegationFailureAsync(
        string actor, IReadOnlySet<string> previous, IReadOnlySet<string> requested, CancellationToken cancellationToken)
    {
        var held = await PermissionsOf(actor, cancellationToken).ConfigureAwait(false);
        var changed = previous.Except(requested).Concat(requested.Except(previous));
        return changed.All(held.Contains)
            ? null
            : AppResponses.Failure<PlatformStaffResponse>(AppError.Forbidden("You can only grant or revoke platform permissions you hold."));
    }

    private Task<bool> AnotherStaffAdministratorExistsAsync(string excludedUserId, CancellationToken cancellationToken)
    {
        return HostUsers().AnyAsync(user => user.Id != excludedUserId && user.IsActive && user.EmailConfirmed && user.TwoFactorEnabled
            && iam.UserClaims.Any(claim => claim.UserId == user.Id && claim.ClaimType == PermissionClaim
                && claim.ClaimValue == PlatformPermissions.ManagePlatformStaff), cancellationToken);
    }

    private async Task<IdentityResult> ReplacePermissionsAsync(AppUser user, IReadOnlySet<string> previous, IReadOnlySet<string> requested)
    {
        var remove = previous.Except(requested).Select(key => new Claim(PermissionClaim, key)).ToList();
        if (remove.Count > 0)
        {
            var removed = await users.RemoveClaimsAsync(user, remove).ConfigureAwait(false);
            if (!removed.Succeeded)
            {
                return removed;
            }
        }

        var add = requested.Except(previous).Select(key => new Claim(PermissionClaim, key)).ToList();
        return add.Count == 0 ? IdentityResult.Success : await users.AddClaimsAsync(user, add).ConfigureAwait(false);
    }

    private async Task<IReadOnlySet<string>> PermissionsOf(string userId, CancellationToken cancellationToken)
    {
        var keys = await StaffGrants().Where(grant => grant.UserId == userId).Select(grant => grant.ClaimValue!)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private IQueryable<IdentityUserClaim<string>> StaffGrants()
    {
        var host = HostTenant;
        return iam.UserClaims.AsNoTracking().Where(claim => claim.ClaimType == PermissionClaim && PlatformKeys.Contains(claim.ClaimValue!)
            && iam.Users.IgnoreQueryFilters().Any(user => user.Id == claim.UserId && user.TenantId == host && !user.IsDeleted));
    }

    private IQueryable<AppUser> HostUsers()
    {
        var host = HostTenant;
        return users.Users.Where(user => user.TenantId == host && !user.IsDeleted);
    }

    private static IReadOnlySet<string> Normalize(IEnumerable<string>? permissions)
        => (permissions ?? []).Where(PlatformPermissions.IsDefined).Select(key => key.Trim().ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static PlatformStaffResponse Describe(AppUser user, IEnumerable<string> permissions)
        => new(user.Id, user.Email ?? string.Empty, user.FirstName, user.LastName, user.IsActive, user.TwoFactorEnabled,
            permissions.Order(StringComparer.Ordinal).ToList());

    private static string Serialize(IEnumerable<string> permissions) => JsonSerializer.Serialize(permissions.Order(StringComparer.Ordinal));

    private static IReadOnlyList<string> Parse(string json) => JsonSerializer.Deserialize<string[]>(json) ?? [];
}
