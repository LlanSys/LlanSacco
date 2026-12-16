using LS.Application.Features.IAM.Users.Commands;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Logging;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LS.Infrastructure.Features.IAM.Authorization;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class DeleteRole(RoleManager<AppRole> roleManager, IamDBContext context, ILogger<DeleteRole> logger)
    : IRequestHandler<DeleteRoleCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var role = await roleManager.FindByIdAsync(command.RoleId).ConfigureAwait(false);

            if (role is null)
            {
                return AppResponses.NotFound<bool>("Role not found.");
            }

            if (IamDelegation.IsProtectedRole(role.Name))
            {
                return AppResponses.Failure<bool>(AppError.Forbidden($"The {IamDelegation.ProtectedRole} role can't be deleted."));
            }

            if (IamDelegation.IsMemberRole(role.Name))
            {
                return AppResponses.Failure<bool>(AppError.Forbidden(DelegationMessages.MemberRoleChange));
            }

            var assignedUserCount = await context.UserRoles
                .AsNoTracking()
                .CountAsync(userRole => userRole.RoleId == role.Id, cancellationToken)
                .ConfigureAwait(false);

            if (assignedUserCount > 0)
            {
                return AppResponses.Failure<bool>($"Role cannot be deleted because it is assigned to {assignedUserCount} user(s). Remove assignments first.");
            }

            var permissionCount = await context.RoleClaims
                .AsNoTracking()
                .CountAsync(roleClaim => roleClaim.RoleId == role.Id, cancellationToken)
                .ConfigureAwait(false);

            if (permissionCount > 0)
            {
                return AppResponses.Failure<bool>($"Role cannot be deleted because it has {permissionCount} permission claim(s). Remove permissions first.");
            }

            role.MarkAsDeleted(command.DeletedBy);
            var result = await roleManager.UpdateAsync(role).ConfigureAwait(false);

            return result.Succeeded
                ? AppResponses.Success("Role deleted.", true)
                : AppResponses.Failure<bool>(string.Join(", ", result.Errors.Select(static error => error.Description)));
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogRoleDeleteError(logger, command.RoleId, ex);
            throw;
        }
    }
}
