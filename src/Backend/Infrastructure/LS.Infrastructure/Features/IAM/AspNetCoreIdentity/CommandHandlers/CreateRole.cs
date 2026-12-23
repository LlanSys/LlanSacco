using LS.Application.Features.IAM.Users.Commands;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.Infrastructure.Logging;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

/// <summary>
/// Creates a workspace role. A deleted role keeps its name, so a role created with that name brings the deleted one back,
/// without permissions or people.
/// </summary>
internal sealed class CreateRole(RoleManager<AppRole> roleManager, IamDBContext iam, ICurrentTenantProvider tenant, ILogger<CreateRole> logger)
    : IRequestHandler<CreateRoleCommand, AppResponse<AdminRoleListResponse>>
{
    public async Task<AppResponse<AdminRoleListResponse>> Handle(CreateRoleCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var roleName = command.Request.Name.Trim();
            if (string.IsNullOrWhiteSpace(roleName))
            {
                return AppResponses.Failure<AdminRoleListResponse>("Role name is required.");
            }

            if (IamDelegation.IsProtectedRole(roleName))
            {
                return AppResponses.Failure<AdminRoleListResponse>(AppError.Forbidden(DelegationMessages.AdministratorRoleChange));
            }

            if (await roleManager.RoleExistsAsync(roleName).ConfigureAwait(false))
            {
                return AppResponses.Conflict<AdminRoleListResponse>("A role with this name already exists.");
            }

            var normalizedName = roleManager.NormalizeKey(roleName);
            var deleted = await iam.Roles.IgnoreQueryFilters().AsTracking()
                .SingleOrDefaultAsync(role => role.TenantId == tenant.TenantId && role.NormalizedName == normalizedName && role.IsDeleted, cancellationToken)
                .ConfigureAwait(false);
            var role = deleted ?? new AppRole { TenantId = tenant.TenantId };
            role.Name = roleName;
            role.DepartmentId = command.Request.DepartmentId;

            if (deleted is not null)
            {
                await ClearAsync(deleted, cancellationToken).ConfigureAwait(false);
            }

            var result = deleted is null
                ? await roleManager.CreateAsync(role).ConfigureAwait(false)
                : await roleManager.UpdateAsync(role).ConfigureAwait(false);

            return result.Succeeded
                ? AppResponses.Success(deleted is null ? "Role created." : "Role created again. It has no permissions yet.", new AdminRoleListResponse(role.Id, role.Name ?? roleName, role.NormalizedName ?? roleName.ToUpperInvariant(), role.DepartmentId, role.DepartmentId.HasValue ? "Department-scoped" : "Global", 0))
                : AppResponses.Failure<AdminRoleListResponse>(string.Join(", ", result.Errors.Select(static error => error.Description)));
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogRoleCreateError(logger, command.Request.Name, ex);
            throw;
        }
    }

    /// <summary>
    /// Brings the role back as if new. A role is deleted only when nobody holds it and it has no permissions, but anything
    /// added to it since is removed too. A role made from a template stays linked to it, with no version applied, so the
    /// Roles page offers the template again. It is saved together with the role.
    /// </summary>
    private async Task ClearAsync(AppRole role, CancellationToken cancellationToken)
    {
        iam.RoleClaims.RemoveRange(await iam.RoleClaims.Where(claim => claim.RoleId == role.Id).ToListAsync(cancellationToken).ConfigureAwait(false));
        iam.UserRoles.RemoveRange(await iam.UserRoles.Where(holder => holder.RoleId == role.Id).ToListAsync(cancellationToken).ConfigureAwait(false));
        role.IsDeleted = false;
        role.DeletedAt = null;
        role.DeletedBy = null;
        role.TemplateVersion = 0;
        role.PendingOptionalPermissionKeys = [];
    }
}
