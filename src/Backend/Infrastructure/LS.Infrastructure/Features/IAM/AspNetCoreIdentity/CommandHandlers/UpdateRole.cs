using LS.Application.Features.IAM.Users.Commands;
using LS.Infrastructure.Logging;
using LS.Persistence.Features.IAM.DataContext;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class UpdateRole(RoleManager<AppRole> roleManager, IamDBContext iam, ILogger<UpdateRole> logger)
    : IRequestHandler<UpdateRoleCommand, AppResponse<AdminRoleListResponse>>
{
    public async Task<AppResponse<AdminRoleListResponse>> Handle(UpdateRoleCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var role = await roleManager.FindByIdAsync(command.RoleId).ConfigureAwait(false);

            if (role is null)
            {
                return AppResponses.NotFound<AdminRoleListResponse>("Role not found.");
            }

            var name = command.Request.Name.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                return AppResponses.Failure<AdminRoleListResponse>("Role name is required.");
            }

            // Full access is tied to the administrator roles' names, so they keep them and no other role takes them.
            var renaming = !string.Equals(role.Name, name, StringComparison.OrdinalIgnoreCase);

            if (renaming && (IamDelegation.IsProtectedRole(role.Name) || IamDelegation.IsProtectedRole(name)))
            {
                return AppResponses.Failure<AdminRoleListResponse>(AppError.Forbidden(DelegationMessages.AdministratorRoleChange));
            }

            if (IamDelegation.IsMemberRole(role.Name) || IamDelegation.IsMemberRole(name))
            {
                return AppResponses.Failure<AdminRoleListResponse>(AppError.Forbidden(DelegationMessages.MemberRoleChange));
            }

            // A deleted role keeps its name. Creating a role with that name brings it back; another role can't take it.
            if (renaming)
            {
                var normalizedName = roleManager.NormalizeKey(name);
                var taken = await iam.Roles.IgnoreQueryFilters().AnyAsync(
                    other => other.TenantId == role.TenantId && other.NormalizedName == normalizedName && other.IsDeleted && other.Id != role.Id,
                    cancellationToken).ConfigureAwait(false);

                if (taken)
                {
                    return AppResponses.Conflict<AdminRoleListResponse>(
                        "A deleted role has this name. Create a role with this name to bring it back, or choose another name.");
                }
            }

            role.Name = name;
            role.DepartmentId = command.Request.DepartmentId;
            var result = await roleManager.UpdateAsync(role).ConfigureAwait(false);

            return result.Succeeded
                ? AppResponses.Success("Role updated.", new AdminRoleListResponse(role.Id, role.Name ?? name, role.NormalizedName ?? name.ToUpperInvariant(), role.DepartmentId, role.DepartmentId.HasValue ? "Department-scoped" : "Global", 0))
                : AppResponses.Failure<AdminRoleListResponse>(string.Join(", ", result.Errors.Select(static error => error.Description)));
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogRoleUpdateError(logger, command.RoleId, ex);
            throw;
        }
    }
}
