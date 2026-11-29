using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.SharedKernel.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SystemRoles = LS.Domain.Features.IAM.Users.Enums.Roles;

namespace LS.Infrastructure.Features.IAM.Provisioning;

/// <summary>
/// Gives a tenant its own copy of the standard roles. Roles are tenant-owned, so every tenant needs this set
/// before its administrators can assign roles. Idempotent: existing roles are left untouched.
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
    }
}
