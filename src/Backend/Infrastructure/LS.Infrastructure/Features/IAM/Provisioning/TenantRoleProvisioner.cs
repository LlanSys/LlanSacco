using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SystemRoles = LS.Domain.Features.IAM.Users.Enums.Roles;

namespace LS.Infrastructure.Features.IAM.Provisioning;

/// <summary>
/// Gives a tenant its own copy of the standard roles. Roles are tenant-owned, so every tenant needs this set
/// before its administrators can assign roles. Idempotent: existing roles are left untouched, except that Tenant
/// Administrator gains any workspace permission it lacks.
/// </summary>
public sealed class TenantRoleProvisioner(IServiceScopeFactory scopeFactory)
{
    public async Task EnsureDefaultRolesAsync(Guid tenantId, string actorId, CancellationToken cancellationToken)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("A tenant is required.", nameof(tenantId));
        }

        // Run in the target tenant's own scope so the tenant filter and write boundary apply to that tenant,
        // even when a platform operator activates another tenant.
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(tenantId, actorId);
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

        foreach (var role in Enum.GetValues<SystemRoles>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var roleName = role.ToDisplayString();
            if (await roleManager.RoleExistsAsync(roleName).ConfigureAwait(false))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new AppRole { Name = roleName, TenantId = tenantId }).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to provision role '{roleName}': {string.Join("; ", result.Errors.Select(error => error.Description))}");
            }
        }

        await EnsureAdministratorAsync(
            roleManager, scope.ServiceProvider.GetRequiredService<IamDBContext>(), tenantId, cancellationToken).ConfigureAwait(false);
    }

    private static async Task EnsureAdministratorAsync(
        RoleManager<AppRole> roleManager,
        IamDBContext iam,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var administrator = await roleManager.FindByNameAsync(RoleAccessRules.TenantAdministratorRole).ConfigureAwait(false);

        if (administrator is null)
        {
            administrator = new AppRole
            {
                Name = RoleAccessRules.TenantAdministratorRole,
                TenantId = tenantId,
                ModuleKey = "iam",
                TemplateKey = RoleAccessRules.TenantAdministratorTemplateKey,
                TemplateVersion = 1
            };
            var result = await roleManager.CreateAsync(administrator).ConfigureAwait(false);

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to provision role '{administrator.Name}': {string.Join("; ", result.Errors.Select(error => error.Description))}");
            }
        }

        if (!string.Equals(administrator.TemplateKey, RoleAccessRules.TenantAdministratorTemplateKey, StringComparison.Ordinal))
        {
            return;
        }

        // The built-in permissions are stored once, under the first workspace; a workspace's own have its tenant id.
        var keys = await iam.Permissions.IgnoreQueryFilters().AsNoTracking()
            .Where(permission => permission.ModuleKey != null
                || (permission.TenantId == tenantId && !permission.IsDeleted && !permission.Key.StartsWith("control_plane.")))
            .Select(permission => permission.Key)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var held = await iam.RoleClaims.AsNoTracking()
            .Where(claim => claim.RoleId == administrator.Id && claim.ClaimType == PlatformAccess.PermissionClaim && claim.ClaimValue != null)
            .Select(claim => claim.ClaimValue!)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var missing = keys.Except(held, StringComparer.OrdinalIgnoreCase).ToArray();

        if (missing.Length == 0)
        {
            return;
        }

        iam.RoleClaims.AddRange(missing.Select(key => new IdentityRoleClaim<string>
        {
            RoleId = administrator.Id,
            ClaimType = PlatformAccess.PermissionClaim,
            ClaimValue = key
        }));
        await iam.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
