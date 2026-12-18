using System.Security.Claims;
using LS.Application.Features.IAM.Permissions.Commands;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;

using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LS.Infrastructure.Logging;
using LS.Infrastructure.Features.IAM.Authorization;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class UpdateRolePermissions(
    RoleManager<AppRole> roleManager,
    IamDBContext context,
    IamDelegation delegation,
    ILogger<UpdateRolePermissions> logger)
    : IRequestHandler<UpdateRolePermissionsCommand, AppResponse<RolePermissionsResponse>>
{
    public async Task<AppResponse<RolePermissionsResponse>> Handle(UpdateRolePermissionsCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var role = await roleManager.FindByIdAsync(command.RoleId).ConfigureAwait(false);

            if (role is null)
            {
                return AppResponses.NotFound<RolePermissionsResponse>("Role not found.");
            }

            if (IamDelegation.IsProtectedRole(role.Name))
            {
                return AppResponses.Failure<RolePermissionsResponse>(AppError.Forbidden(DelegationMessages.AdministratorRolePermissions));
            }

            var requestedKeys = command.Request.PermissionKeys
                .Where(static key => !string.IsNullOrWhiteSpace(key))
                .Select(static key => key.Trim().ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (requestedKeys.Count > 0 && IamDelegation.IsMemberRole(role.Name))
            {
                return AppResponses.Failure<RolePermissionsResponse>(AppError.Forbidden(DelegationMessages.MemberRolePermissions));
            }

            // Platform permissions are granted to individual host-tenant staff, never through a role.
            var platformKeys = requestedKeys.Where(PlatformPermissions.IsDefined).ToList();

            if (platformKeys.Count > 0)
            {
                return AppResponses.Failure<RolePermissionsResponse>($"Platform permission(s) cannot be assigned to roles: {string.Join(", ", platformKeys)}.");
            }

            var existingClaims = (await roleManager.GetClaimsAsync(role).ConfigureAwait(false))
                .Where(static claim => claim.Type == "permission")
                .ToList();

            var addedKeys = requestedKeys
                .Except(existingClaims.Select(static claim => claim.Value), StringComparer.OrdinalIgnoreCase)
                .ToArray();

            // Only added permissions must work now, so saving keeps those that wait for a module to return. Built-in
            // permissions come from the module catalogue; the workspace's own rows can also be inactive or scoped to another department.
            var blockedKeys = await context.Permissions
                .AsNoTracking()
                .Where(permission => addedKeys.Contains(permission.Key) && (!permission.IsActive || (permission.DepartmentId != null && permission.DepartmentId != role.DepartmentId)))
                .Select(static permission => permission.Key)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var invalidKeys = (await delegation.FindUnavailableAsync(addedKeys, cancellationToken).ConfigureAwait(false))
                .Union(blockedKeys, StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.Ordinal)
                .ToList();

            if (invalidKeys.Count > 0)
            {
                return AppResponses.Failure<RolePermissionsResponse>($"Unknown, inactive, or out-of-scope permission(s): {string.Join(", ", invalidKeys)}.");
            }

            var changedKeys = addedKeys
                .Concat(existingClaims.Select(static claim => claim.Value)
                    .Except(requestedKeys, StringComparer.OrdinalIgnoreCase));

            if (!delegation.CanDelegate(changedKeys))
            {
                return AppResponses.Failure<RolePermissionsResponse>(AppError.Forbidden(DelegationMessages.Permissions));
            }

            // A permission given by hand no longer waits for its module, so removing it later keeps it removed.
            if (role.PendingOptionalPermissionKeys.Intersect(requestedKeys, StringComparer.OrdinalIgnoreCase).Any())
            {
                role.PendingOptionalPermissionKeys = [.. role.PendingOptionalPermissionKeys.Except(requestedKeys, StringComparer.OrdinalIgnoreCase)];
                var updateResult = await roleManager.UpdateAsync(role).ConfigureAwait(false);

                if (!updateResult.Succeeded)
                {
                    return AppResponses.Failure<RolePermissionsResponse>(string.Join(", ", updateResult.Errors.Select(static error => error.Description)));
                }
            }

            foreach (var claim in existingClaims.Where(claim => !requestedKeys.Contains(claim.Value, StringComparer.OrdinalIgnoreCase)))
            {
                var removeResult = await roleManager.RemoveClaimAsync(role, claim).ConfigureAwait(false);

                if (!removeResult.Succeeded)
                {
                    return AppResponses.Failure<RolePermissionsResponse>(string.Join(", ", removeResult.Errors.Select(static error => error.Description)));
                }
            }

            var existingKeys = existingClaims
                .Select(static claim => claim.Value)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var key in requestedKeys.Where(key => !existingKeys.Contains(key)))
            {
                var addResult = await roleManager.AddClaimAsync(role, new Claim("permission", key)).ConfigureAwait(false);

                if (!addResult.Succeeded)
                {
                    return AppResponses.Failure<RolePermissionsResponse>(string.Join(", ", addResult.Errors.Select(static error => error.Description)));
                }
            }

            return AppResponses.Success(
                "Role permissions updated.",
                new RolePermissionsResponse(role.Id, role.Name ?? string.Empty, requestedKeys));
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogRoleUpdateError(logger, command.RoleId, ex);
            throw;
        }
    }
}
