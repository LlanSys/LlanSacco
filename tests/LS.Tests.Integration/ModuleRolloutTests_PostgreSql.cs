using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Application.Features.ControlPlane.Tenants.Queries;
using LS.Application.Features.IAM.Permissions.Commands;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.ControlPlane.Provisioning;
using LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.SharedKernel.Features.ControlPlane.Modules;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LS.Tests.Integration;

/// <summary>
/// What a workspace's roles receive when its modules change. Ported from StarterTemplate's ModuleRolloutTests and extended
/// with SACCO job roles, which LlanSacco creates from the templates of each enabled module.
/// </summary>
public sealed class ModuleRolloutTests_PostgreSql(WorkspaceHost host) : IClassFixture<WorkspaceHost>
{
    private const string Administrator = "Tenant Administrator";
    private const string Teller = "Teller";
    private const string TakeRepayments = "repayments.create";

    [Fact]
    public async Task A_new_workspace_gets_only_the_roles_its_modules_need()
    {
        var workspace = await host.AddWorkspaceAsync();
        await GrantAsync(workspace);

        Assert.Equal(["Employee (General)", "Member", Administrator], await RoleNamesAsync(workspace));
        Assert.Empty(await PermissionsAsync(workspace, "Member"));
        var administrator = await PermissionsAsync(workspace, Administrator);
        Assert.Contains("roles.view", administrator);
        Assert.DoesNotContain("members.view", administrator);
        Assert.DoesNotContain(administrator, key => key.StartsWith("control_plane.", StringComparison.Ordinal));

        await EnableAsync(workspace, "hr");

        Assert.Equal(["Employee (General)", "HR Officer", "Member", "Payroll Approver", "Payroll Officer", Administrator], await RoleNamesAsync(workspace));
        Assert.Equal(["employees.view", "hr.payroll.run", "hr.payroll.view"], await PermissionsAsync(workspace, "Payroll Officer"));
        Assert.Contains("employees.view", await PermissionsAsync(workspace, Administrator));
    }

    [Fact]
    public async Task A_job_role_gains_optional_permissions_when_their_module_arrives()
    {
        var workspace = await WorkspaceWithBankingAsync();
        var other = await WorkspaceWithBankingAsync();

        Assert.Equal(["banking-accounts.view", "banking-transactions.post", "banking-transactions.reverse", "members.view"], await PermissionsAsync(workspace, Teller));
        Assert.Equal((2, TakeRepayments), await TemplateStateAsync(workspace, Teller));

        await EnableAsync(workspace, "loans");

        Assert.Contains(TakeRepayments, await PermissionsAsync(workspace, Teller));
        Assert.Equal((2, string.Empty), await TemplateStateAsync(workspace, Teller));
        Assert.DoesNotContain(TakeRepayments, await PermissionsAsync(other, Teller));
        Assert.DoesNotContain(TakeRepayments, await PermissionsAsync(other, Administrator));
    }

    [Fact]
    public async Task Enabling_a_module_again_restores_the_administrator_but_not_what_was_taken_from_a_job_role()
    {
        var workspace = await WorkspaceWithBankingAsync();
        await EnableAsync(workspace, "loans");
        var administrator = await PermissionsAsync(workspace, Administrator);
        await RemovePermissionAsync(workspace, Administrator, TakeRepayments);
        await RemovePermissionAsync(workspace, Teller, TakeRepayments);
        await RemovePermissionAsync(workspace, Teller, "members.view");
        var teller = await PermissionsAsync(workspace, Teller);

        await DisableAsync(workspace, "loans");
        await GrantAsync(workspace);
        Assert.DoesNotContain(TakeRepayments, await PermissionsAsync(workspace, Administrator));

        await EnableAsync(workspace, "loans");
        Assert.Equal(administrator, await PermissionsAsync(workspace, Administrator));
        Assert.Equal(teller, await PermissionsAsync(workspace, Teller));
    }

    [Fact]
    public async Task Every_deployed_module_can_be_enabled_after_those_it_needs()
    {
        var workspace = await host.AddWorkspaceAsync();
        Assert.Equal("Enable these modules first: Accounting, Membership.", (await AddAsync(workspace, "banking")).Error?.Message);
        Assert.Contains("not available", (await AddAsync(workspace, "not-deployed")).Error?.Message, StringComparison.Ordinal);

        var waiting = DeployedModuleManifest.Modules.Except(DeployedModuleManifest.EssentialModules, StringComparer.Ordinal).ToList();

        while (waiting.Count > 0)
        {
            var before = waiting.Count;

            foreach (var module in waiting.ToArray())
            {
                if ((await AddAsync(workspace, module)).IsSuccess)
                {
                    waiting.Remove(module);
                }
            }

            Assert.True(waiting.Count < before, $"These modules can never be enabled: {string.Join(", ", waiting)}.");
        }
    }

    [Fact]
    public async Task A_module_others_need_stays_until_they_are_gone()
    {
        var workspace = await WorkspaceWithBankingAsync();

        Assert.Equal("These modules need it, so remove them first: Banking.", (await RemoveAsync(workspace, "accounting")).Error?.Message);

        // An expired module no longer needs anything.
        await ExpireAsync(workspace, "banking");
        await DisableAsync(workspace, "accounting");

        Assert.Equal("Enable these modules first: Accounting.", (await AddAsync(workspace, "banking")).Error?.Message);
        await EnableAsync(workspace, "accounting");
        await EnableAsync(workspace, "banking");
    }

    [Fact]
    public async Task An_existing_workspaces_own_choices_about_roles_are_kept()
    {
        var workspace = await host.AddWorkspaceAsync("hr", "membership");
        await AddRoleAsync(workspace, new AppRole { Name = "HR Officer", TemplateKey = "hr-officer", ModuleKey = "hr" }, "employees.view", "library.view");
        await AddRoleAsync(workspace, new AppRole { Name = "Payroll Officer" }, "employees.view");
        await AddRoleAsync(workspace, new AppRole { Name = "Salaries", TemplateKey = "payroll-approver", ModuleKey = "hr" });
        await AddRoleAsync(workspace, new AppRole { Name = "Compliance Officer", TemplateKey = "compliance-officer", ModuleKey = "membership", IsDeleted = true });

        await GrantAsync(workspace);

        // Only what was missing is added: no linked, renamed, deleted or own role is changed or made twice.
        Assert.Equal(
            ["Employee (General)", "HR Officer", "Member", "Membership Officer", "Payroll Officer", "Salaries", Administrator],
            await RoleNamesAsync(workspace));

        Assert.Equal(["employees.view", "library.view"], await PermissionsAsync(workspace, "HR Officer"));
        Assert.Equal((0, string.Empty), await TemplateStateAsync(workspace, "HR Officer"));
        Assert.Equal(["employees.view"], await PermissionsAsync(workspace, "Payroll Officer"));
        Assert.Empty(await PermissionsAsync(workspace, "Salaries"));
    }

    [Fact]
    public async Task The_operator_confirms_exactly_what_the_roles_then_gain()
    {
        var workspace = await WorkspaceWithBankingAsync();
        var administrator = await PermissionsAsync(workspace, Administrator);
        var roles = await RoleNamesAsync(workspace);

        var preview = (await PreviewAsync(workspace, " Loans ")).Data!;

        Assert.True(preview.CanListRoles);
        Assert.Equal(roles, await RoleNamesAsync(workspace));
        Assert.Equal(administrator, await PermissionsAsync(workspace, Administrator));
        Assert.Equal(
            ["Collections Officer", "Credit Committee Member", "Credit Officer", "Loan Disbursement Officer"],
            preview.Roles.Where(role => role.IsNew).Select(role => role.RoleName));

        Assert.Single(preview.Roles.Single(role => role.RoleName == Teller).Permissions);
        Assert.DoesNotContain(preview.Roles, role => role.RoleName is "Member" or "Employee (General)");

        await EnableAsync(workspace, "loans");

        Assert.Equal(
            preview.Roles.Single(role => role.RoleName == Administrator).Permissions.Count,
            (await PermissionsAsync(workspace, Administrator)).Length - administrator.Length);

        Assert.Equal(preview.Roles.Where(role => role.IsNew).Select(role => role.RoleName), (await RoleNamesAsync(workspace)).Except(roles));
    }

    [Fact]
    public async Task The_preview_shows_permissions_that_start_working_again_and_refuses_what_cannot_be_enabled()
    {
        var workspace = await WorkspaceWithBankingAsync();
        Assert.False((await PreviewAsync(workspace, "checkoff")).IsSuccess);
        Assert.False((await PreviewAsync(workspace, "banking")).IsSuccess);
        Assert.Equal(ErrorType.NotFound, (await PreviewAsync(Guid.CreateVersion7(), "hr")).Error?.Type);

        await DisableAsync(workspace, "banking");
        var again = (await PreviewAsync(workspace, "banking")).Data!;

        Assert.DoesNotContain(again.Roles, role => role.IsNew);
        Assert.Equal(3, again.Roles.Single(role => role.RoleName == Teller).Permissions.Count);
    }

    [Fact]
    public async Task Only_the_stamp_that_owns_a_workspace_changes_or_lists_its_roles()
    {
        var workspace = await host.AddWorkspaceAsync("hr");

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var elsewhere = Access(scope, Guid.CreateVersion7());
            await elsewhere.ReconcileAsync(CancellationToken.None);
            await elsewhere.GrantAvailableAsync(workspace, CancellationToken.None);
            var preview = await elsewhere.PreviewAsync(workspace, "membership", CancellationToken.None);
            Assert.False(preview.CanListRoles);
            Assert.Empty(await RoleNamesAsync(workspace));

            await Access(scope, Tenant.PlatformTenantId).ReconcileAsync(CancellationToken.None);
        }

        Assert.Contains("HR Officer", await RoleNamesAsync(workspace));
    }

    [Fact]
    public async Task A_module_stays_enabled_when_its_roles_fail_and_the_next_sweep_finishes_them()
    {
        var workspace = await host.AddWorkspaceAsync();
        await GrantAsync(workspace);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var handler = ActivatorUtilities.CreateInstance<AddTenantModuleCommandHandler>(scope.ServiceProvider, new FailingAccess());
            var response = await handler.Handle(
                new AddTenantModuleCommand(workspace, new AddTenantModuleRequest { ModuleKey = "hr" }), CancellationToken.None);

            Assert.True(response.IsSuccess, response.Message);
            Assert.Contains("hr", response.Data!.EnabledModules);
        }

        Assert.DoesNotContain("HR Officer", await RoleNamesAsync(workspace));
        await ReconcileAsync();
        Assert.Contains("HR Officer", await RoleNamesAsync(workspace));
    }

    [Fact]
    public async Task Hosts_sweeping_at_once_never_create_a_role_or_permission_twice()
    {
        var workspace = await WorkspaceWithBankingAsync();
        await AddAssignmentAsync(workspace, "loans");

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ReconcileAsync()));

        foreach (var role in new[] { Administrator, Teller, "Credit Officer" })
        {
            var permissions = await PermissionsAsync(workspace, role);
            Assert.Equal(permissions.Distinct(StringComparer.Ordinal), permissions);
            Assert.Contains(role == Teller ? TakeRepayments : "applications.view", permissions);
        }
    }

    [Fact]
    public async Task A_waiting_permission_given_by_hand_and_then_removed_stays_removed()
    {
        // Loans is on but no sweep has run, so Teller still waits for its optional permission.
        var workspace = await WorkspaceWithBankingAsync();
        await AddAssignmentAsync(workspace, "loans");
        await AddPermissionAsync(workspace, Administrator, TakeRepayments);
        var held = await PermissionsAsync(workspace, Teller);

        Assert.True((await UpdatePermissionsAsync(workspace, Teller, [.. held, TakeRepayments])).IsSuccess);
        Assert.Equal((2, string.Empty), await TemplateStateAsync(workspace, Teller));
        Assert.True((await UpdatePermissionsAsync(workspace, Teller, held)).IsSuccess);

        await GrantAsync(workspace);
        Assert.Equal(held, await PermissionsAsync(workspace, Teller));
    }

    private async Task<Guid> WorkspaceWithBankingAsync()
    {
        var workspace = await host.AddWorkspaceAsync("accounting", "membership");
        await EnableAsync(workspace, "banking");
        return workspace;
    }

    private async Task GrantAsync(Guid workspace)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IWorkspaceAdministratorAccess>().GrantAvailableAsync(workspace, CancellationToken.None);
    }

    private async Task ReconcileAsync()
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IWorkspaceAdministratorAccess>().ReconcileAsync(CancellationToken.None);
    }

    private static WorkspaceAdministratorAccess Access(AsyncServiceScope scope, Guid stamp)
        => ActivatorUtilities.CreateInstance<WorkspaceAdministratorAccess>(
            scope.ServiceProvider, Options.Create(new OrgSettings { DeploymentStampId = stamp }));

    private async Task EnableAsync(Guid workspace, string module)
    {
        var response = await AddAsync(workspace, module);
        Assert.True(response.IsSuccess, response.Error?.Message);
    }

    private async Task DisableAsync(Guid workspace, string module)
    {
        var response = await RemoveAsync(workspace, module);
        Assert.True(response.IsSuccess, response.Error?.Message);
    }

    private async Task<AppResponse<TenantResponse>> AddAsync(Guid workspace, string module)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await ActivatorUtilities.CreateInstance<AddTenantModuleCommandHandler>(scope.ServiceProvider)
            .Handle(new AddTenantModuleCommand(workspace, new AddTenantModuleRequest { ModuleKey = module }), CancellationToken.None);
    }

    private async Task<AppResponse<TenantResponse>> RemoveAsync(Guid workspace, string module)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await ActivatorUtilities.CreateInstance<RemoveTenantModuleCommandHandler>(scope.ServiceProvider)
            .Handle(new RemoveTenantModuleCommand(workspace, new RemoveTenantModuleRequest { ModuleKey = module }), CancellationToken.None);
    }

    private async Task<AppResponse<ModuleAccessPreviewResponse>> PreviewAsync(Guid workspace, string module)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await ActivatorUtilities.CreateInstance<PreviewTenantModuleQueryHandler>(scope.ServiceProvider)
            .Handle(new PreviewTenantModuleQuery(workspace, module), CancellationToken.None);
    }

    private async Task<AppResponse<RolePermissionsResponse>> UpdatePermissionsAsync(Guid workspace, string roleName, string[] permissions)
    {
        var held = await PermissionsAsync(workspace, Administrator);
        await using var scope = host.Scope(workspace);
        WorkspaceHost.SignIn(scope, held);
        var role = await scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>().FindByNameAsync(roleName);
        return await ActivatorUtilities.CreateInstance<UpdateRolePermissions>(scope.ServiceProvider)
            .Handle(new UpdateRolePermissionsCommand(role!.Id, new UpdateRolePermissionsRequest(permissions), "test"), CancellationToken.None);
    }

    private async Task<string[]> RoleNamesAsync(Guid workspace)
    {
        await using var scope = host.Scope(workspace);
        var names = await scope.ServiceProvider.GetRequiredService<IamDBContext>().Roles.Select(role => role.Name!).ToArrayAsync();
        return [.. names.Order(StringComparer.Ordinal)];
    }

    /// <summary>Every stored permission row, sorted and not deduplicated, so equality also detects duplicates.</summary>
    private async Task<string[]> PermissionsAsync(Guid workspace, string roleName)
    {
        await using var scope = host.Scope(workspace);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var role = await iam.Roles.SingleAsync(item => item.Name == roleName);
        var keys = await iam.RoleClaims.Where(claim => claim.RoleId == role.Id && claim.ClaimType == "permission")
            .Select(claim => claim.ClaimValue!)
            .ToArrayAsync();

        return [.. keys.Order(StringComparer.Ordinal)];
    }

    private async Task<(int Version, string Waiting)> TemplateStateAsync(Guid workspace, string roleName)
    {
        await using var scope = host.Scope(workspace);
        var role = await scope.ServiceProvider.GetRequiredService<IamDBContext>().Roles.SingleAsync(item => item.Name == roleName);
        return (role.TemplateVersion, string.Join(", ", role.PendingOptionalPermissionKeys));
    }

    private async Task AddRoleAsync(Guid workspace, AppRole role, params string[] permissions)
    {
        await using var scope = host.Scope(workspace);
        role.TenantId = workspace;
        Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>().CreateAsync(role)).Succeeded);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        iam.RoleClaims.AddRange(permissions.Select(key => new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = "permission", ClaimValue = key }));
        await iam.SaveChangesAsync();
    }

    private async Task AddPermissionAsync(Guid workspace, string roleName, string permission)
    {
        await using var scope = host.Scope(workspace);
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();
        Assert.True((await roles.AddClaimAsync((await roles.FindByNameAsync(roleName))!, new("permission", permission))).Succeeded);
    }

    private async Task RemovePermissionAsync(Guid workspace, string roleName, string permission)
    {
        await using var scope = host.Scope(workspace);
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();
        Assert.True((await roles.RemoveClaimAsync((await roles.FindByNameAsync(roleName))!, new("permission", permission))).Succeeded);
    }

    private async Task AddAssignmentAsync(Guid workspace, string module)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var plane = scope.ServiceProvider.GetRequiredService<ControlPlaneDBContext>();
        plane.TenantModules.Add(new TenantModule { TenantId = workspace, ModuleKey = module, CreatedBy = "fixture" });
        await plane.SaveChangesAsync();
    }

    private async Task ExpireAsync(Guid workspace, string module)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var plane = scope.ServiceProvider.GetRequiredService<ControlPlaneDBContext>();
        (await plane.TenantModules.SingleAsync(item => item.TenantId == workspace && item.ModuleKey == module)).ExpiresAt = DateTimeOffset.UnixEpoch;
        await plane.SaveChangesAsync();
    }

    private sealed class FailingAccess : IWorkspaceAdministratorAccess
    {
        public Task GrantAvailableAsync(Guid tenantId, CancellationToken cancellationToken) => throw new InvalidOperationException("Simulated IAM failure.");

        public Task<ModuleAccessPreviewResponse> PreviewAsync(Guid tenantId, string moduleKey, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Simulated IAM failure.");

        public Task<IReadOnlyList<RoleTemplateReviewResponse>> ListTemplateReviewsAsync(CancellationToken cancellationToken)
            => throw new InvalidOperationException("Simulated IAM failure.");

        public Task ReconcileAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("Simulated IAM failure.");
    }
}
