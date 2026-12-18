using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.SharedKernel.Features.IAM.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Infrastructure.Features.IAM.Provisioning;

/// <summary>
/// Gives a tenant the two roles that are nobody's job: Member, which portal access gives to members, and Tenant
/// Administrator. Both start without permissions; <see cref="IWorkspaceAdministratorAccess"/> grants the administrator's,
/// and creates the job roles from the templates of the tenant's modules. Idempotent.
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

        AppRole[] roles =
        [
            new() { Name = IamDelegation.MemberRole, TenantId = tenantId },
            new()
            {
                Name = RoleAccessRules.TenantAdministratorRole,
                TenantId = tenantId,
                ModuleKey = "iam",
                TemplateKey = RoleAccessRules.TenantAdministratorTemplateKey,
                TemplateVersion = 1
            }
        ];

        foreach (var role in roles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (await roleManager.RoleExistsAsync(role.Name!).ConfigureAwait(false))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(role).ConfigureAwait(false);

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to provision role '{role.Name}': {string.Join("; ", result.Errors.Select(error => error.Description))}");
            }
        }
    }
}
