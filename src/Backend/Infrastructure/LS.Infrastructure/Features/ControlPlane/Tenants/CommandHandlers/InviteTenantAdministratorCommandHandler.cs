using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Features.IAM.Provisioning;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;

/// <summary>
/// A platform operator invites a tenant's administrator. Everything identity-related runs in the target tenant's own
/// scope, so tenant ownership and the identity write boundary apply to that tenant. The account gets the tenant's
/// own Tenant Administrator role and a one-time set-password link on the tenant's UI; the existing password-change
/// and MFA-enrolment gates hold it until both are done. Inviting again re-issues the link while the account is not
/// yet active.
/// </summary>
internal sealed class InviteTenantAdministratorCommandHandler(
    IControlPlaneUnitOfWork controlPlane,
    TenantRoleProvisioner roleProvisioner,
    IWorkspaceAdministratorAccess administratorAccess,
    IServiceScopeFactory scopeFactory,
    ICurrentActorProvider actorProvider) : IRequestHandler<InviteTenantAdministratorCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(InviteTenantAdministratorCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = actorProvider.ActorId;

        var tenant = await controlPlane.TenantRepository.FindByIdAsync(request.TenantId, cancellationToken).ConfigureAwait(false);

        if (tenant is null)
        {
            return AppResponses.NotFound<bool>("Tenant not found.");
        }

        if (tenant.Status != TenantStatus.Active)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("Activate the tenant before inviting its administrator."));
        }

        if (string.IsNullOrWhiteSpace(tenant.DedicatedFrontendOrigin))
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule(
                "Set the tenant's UI address before inviting its administrator, so the invitation opens in that tenant."));
        }

        // The role must exist to be given here. When another stamp owns the workspace, its worker grants the permissions.
        await roleProvisioner.EnsureDefaultRolesAsync(tenant.Id, actor, cancellationToken).ConfigureAwait(false);
        await administratorAccess.GrantAvailableAsync(tenant.Id, cancellationToken).ConfigureAwait(false);

        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(tenant.Id, actor);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var iam = scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>();
        var activator = scope.ServiceProvider.GetRequiredService<IamAccessActivator>();

        if (!activator.CanBuildActivationLinks)
        {
            return AppResponses.Failure<bool>(AppError.DependencyUnavailable(
                "IAM provisioning is not configured. Set EmailSettings:ClientBaseUrl so activation links can be sent."));
        }

        var adminRole = RoleAccessRules.TenantAdministratorRole;
        var email = request.Email.Trim();
        AppUser? user = null;
        var created = false;
        string[] rolesAdded = [];

        var write = await iam.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                created = false;
                rolesAdded = [];
                user = await users.Users.SingleOrDefaultAsync(account => account.NormalizedEmail == email.ToUpperInvariant(), cancellationToken)
                    .ConfigureAwait(false);

                if (user is { IsActive: true })
                {
                    return AppResponses.Failure<bool>(AppError.Conflict("This person already has active access to the tenant."));
                }

                // A deactivated account was switched off deliberately. Inviting must not quietly bring it back as the
                // tenant's administrator; it has to be reactivated in the tenant first.
                if (user is { DeactivatedAt: not null })
                {
                    return AppResponses.Failure<bool>(AppError.Conflict(
                        "This person's account in the tenant was deactivated. Reactivate it in the tenant, or invite a different email address."));
                }

                if (user is null)
                {
                    user = AppUser.Create(tenant.Id, null, email, request.FirstName.Trim(), request.LastName.Trim(), email, string.Empty, actor);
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

                user.GrantAccess(actor, [adminRole]);
                user.EmailConfirmed = true;
                var updated = await users.UpdateAsync(user).ConfigureAwait(false);

                if (!updated.Succeeded)
                {
                    return AppResponses.Failure<bool>(AppError.BusinessRule(updated.Errors.First().Description));
                }

                if (!await users.IsInRoleAsync(user, adminRole).ConfigureAwait(false))
                {
                    var roleResult = await users.AddToRoleAsync(user, adminRole).ConfigureAwait(false);

                    if (!roleResult.Succeeded)
                    {
                        return AppResponses.Failure<bool>(AppError.BusinessRule(roleResult.Errors.First().Description));
                    }

                    rolesAdded = [adminRole];
                }

                return AppResponses.Success(true);
            },
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess)
            .ConfigureAwait(false);

        if (!write.IsSuccess)
        {
            return write;
        }

        var stamp = user!.ConcurrencyStamp;
        var sent = await activator.SendActivationEmailAsync(user, created, cancellationToken).ConfigureAwait(false);

        if (!sent.IsSuccess)
        {
            await activator.RollBackActivationAsync(user.Id, stamp, rolesAdded, actor).ConfigureAwait(false);
            return AppResponses.Failure<bool>(AppError.DependencyUnavailable(
                "The invitation email could not be sent, so the invitation was not issued. Check email settings and try again."));
        }

        return AppResponses.Success("Invitation sent. The administrator sets a password and enrols MFA on first sign-in.", true);
    }
}
