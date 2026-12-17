using System.Security.Claims;
using LS.Application.Features.IAM.Users.Commands;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LS.Infrastructure.Logging;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.SharedKernel.Features.ControlPlane;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class UpdateUserPermissions(
    UserManager<AppUser> userManager,
    IamDBContext context,
    IamDelegation delegation,
    ILogger<UpdateUserPermissions> logger)
    : IRequestHandler<UpdateUserPermissionsCommand, AppResponse<UserPermissionsResponse>>
{
    public async Task<AppResponse<UserPermissionsResponse>> Handle(UpdateUserPermissionsCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var user = await userManager.FindByIdAsync(command.UserId).ConfigureAwait(false);

            if (user is null)
            {
                return AppResponses.NotFound<UserPermissionsResponse>("User not found.");
            }

            var requestedKeys = command.Request.PermissionKeys
                .Where(static key => !string.IsNullOrWhiteSpace(key))
                .Select(static key => key.Trim().ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();

            // Platform permissions are direct grants managed only through Platform staff, with its own delegation,
            // last-administrator rule and audit trail. They are refused here and existing ones are left untouched.
            if (requestedKeys.Any(PlatformPermissions.IsDefined))
            {
                return AppResponses.Failure<UserPermissionsResponse>(AppError.Forbidden(DelegationMessages.PlatformPermissions));
            }

            var existingClaims = (await userManager.GetClaimsAsync(user).ConfigureAwait(false))
                .Where(static claim => claim.Type == "permission" && !PlatformPermissions.IsDefined(claim.Value))
                .ToList();

            var addedKeys = requestedKeys
                .Except(existingClaims.Select(static claim => claim.Value), StringComparer.OrdinalIgnoreCase)
                .ToArray();

            // Only added permissions must work now, so saving keeps those that wait for a module to return. Built-in
            // permissions come from the module catalogue; the workspace's own rows can also be inactive.
            var blockedKeys = await context.Permissions
                .AsNoTracking()
                .Where(permission => addedKeys.Contains(permission.Key) && !permission.IsActive)
                .Select(static permission => permission.Key)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var invalidKeys = (await delegation.FindUnavailableAsync(addedKeys, cancellationToken).ConfigureAwait(false))
                .Union(blockedKeys, StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.Ordinal)
                .ToList();

            if (invalidKeys.Count > 0)
            {
                return AppResponses.Failure<UserPermissionsResponse>($"Unknown or inactive permission(s): {string.Join(", ", invalidKeys)}.");
            }

            var changedKeys = addedKeys
                .Concat(existingClaims.Select(static claim => claim.Value)
                    .Except(requestedKeys, StringComparer.OrdinalIgnoreCase));

            if (!delegation.CanDelegate(changedKeys))
            {
                return AppResponses.Failure<UserPermissionsResponse>(AppError.Forbidden(DelegationMessages.Permissions));
            }

            foreach (var claim in existingClaims.Where(claim => !requestedKeys.Contains(claim.Value, StringComparer.OrdinalIgnoreCase)))
            {
                var removeResult = await userManager.RemoveClaimAsync(user, claim).ConfigureAwait(false);

                if (!removeResult.Succeeded)
                {
                    return AppResponses.Failure<UserPermissionsResponse>(string.Join(", ", removeResult.Errors.Select(static error => error.Description)));
                }
            }

            var existingKeys = existingClaims.Select(static claim => claim.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var key in requestedKeys.Where(key => !existingKeys.Contains(key)))
            {
                var addResult = await userManager.AddClaimAsync(user, new Claim("permission", key)).ConfigureAwait(false);

                if (!addResult.Succeeded)
                {
                    return AppResponses.Failure<UserPermissionsResponse>(string.Join(", ", addResult.Errors.Select(static error => error.Description)));
                }
            }

            return AppResponses.Success("User permissions updated.", new UserPermissionsResponse(user.Id, user.UserName ?? user.Email ?? user.Id, requestedKeys));
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogUpdateUserError(logger, command.UserId, ex);
            throw;
        }
    }
}
