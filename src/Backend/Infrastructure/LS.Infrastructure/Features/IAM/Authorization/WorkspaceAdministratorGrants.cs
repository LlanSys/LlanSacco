using LS.Application.Features.IAM.Permissions;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.IAM.Authorization;

internal sealed class WorkspaceAdministratorGrants(IamDBContext iam) : IWorkspaceAdministratorGrants
{
    public async Task AddAsync(string permissionKey, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permissionKey);

        // Roles are tenant-scoped; the query filter limits this to the current workspace.
        var roleId = await iam.Roles.AsNoTracking()
            .Where(role => role.Name == RoleAccessRules.TenantAdministratorRole
                && role.TemplateKey == RoleAccessRules.TenantAdministratorTemplateKey)
            .Select(role => role.Id)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        if (roleId is null || await iam.RoleClaims.AnyAsync(
            claim => claim.RoleId == roleId && claim.ClaimType == PlatformAccess.PermissionClaim && claim.ClaimValue == permissionKey,
            cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        iam.RoleClaims.Add(new IdentityRoleClaim<string>
        {
            RoleId = roleId,
            ClaimType = PlatformAccess.PermissionClaim,
            ClaimValue = permissionKey
        });
    }
}
