using LS.Application.Features.ControlPlane.Modules.Commands;
using LS.Application.Features.ControlPlane.Modules.Queries;
using LS.Application.Features.ControlPlane.Modules.Validators;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Application.Features.ControlPlane.Tenants.Queries;
using LS.Application.Features.IAM.Permissions.Contracts;
using LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Integration;

/// <summary>What operators change about modules in the Control Panel, and what workspaces get from it.</summary>
public sealed class ModuleManagementTests_PostgreSql(WorkspaceHost host) : IClassFixture<WorkspaceHost>
{
    [Fact]
    public async Task Disabling_a_module_stops_it_and_what_depends_on_it_until_it_is_enabled_again()
    {
        var workspace = await host.AddWorkspaceAsync("accounting", "membership", "banking", "loans", "hr");
        var modules = await ModulesAsync();
        var membership = modules.Single(module => module.Key == "membership");
        Assert.Equal(["Banking", "Checkoff", "Data take-on", "Loans"], membership.Dependents);
        Assert.True(membership.Workspaces >= 1);

        await ChangeAsync("membership", ModuleLifecycleAction.Disable);
        try
        {
            var states = await TenantModulesAsync(workspace);
            Assert.Equal((TenantModuleState.Stopped, "Switched off for every workspace."), (states["membership"].State, states["membership"].Problem));
            Assert.Equal((TenantModuleState.Stopped, "Waiting for Membership."), (states["banking"].State, states["banking"].Problem));
            Assert.Equal((TenantModuleState.Stopped, "Waiting for Banking, Membership."), (states["loans"].State, states["loans"].Problem));
            Assert.Equal(TenantModuleState.Working, states["hr"].State);
        }
        finally
        {
            await ChangeAsync("membership", ModuleLifecycleAction.Enable);
        }

        Assert.Equal(TenantModuleState.Working, (await TenantModulesAsync(workspace))["loans"].State);
    }

    [Theory]
    [InlineData("core", ModuleLifecycleAction.Disable, "Every workspace needs this module")]
    [InlineData("iam", ModuleLifecycleAction.Retire, "Every workspace needs this module")]
    [InlineData("loans", ModuleLifecycleAction.Retire, "retire them first: Checkoff, Data take-on")]
    public async Task A_module_that_is_needed_stays(string module, ModuleLifecycleAction action, string reason)
    {
        var response = await TryChangeAsync(module, action);

        Assert.False(response.IsSuccess);
        Assert.Contains(reason, response.Message, StringComparison.Ordinal);
        Assert.True((await ModulesAsync()).Single(item => item.Key == module) is { IsActive: true, IsRetired: false });
    }

    [Fact]
    public async Task Retiring_a_module_is_final()
    {
        await ChangeAsync("showcase", ModuleLifecycleAction.Retire);

        Assert.False((await TryChangeAsync("showcase", ModuleLifecycleAction.Enable)).IsSuccess);
        Assert.False((await SendAsync(new SaveModuleFlagCommand("showcase", new SaveModuleFlagRequest(Guid.Empty, "beta", "Beta", true)))).IsSuccess);
        Assert.DoesNotContain("showcase", (await TenantModulesAsync(await host.AddWorkspaceAsync())).Keys);
    }

    [Fact]
    public async Task A_renamed_module_keeps_its_key_and_dependencies()
    {
        var before = (await ModulesAsync()).Single(module => module.Key == "payments");

        Assert.True((await SendAsync(new SaveModuleCommand(before.Id, new SaveModuleRequest(" Online payments ", " Card and mobile money. ")))).IsSuccess);

        var after = (await ModulesAsync()).Single(module => module.Id == before.Id);
        Assert.Equal(("payments", "Online payments", "Card and mobile money."), (after.Key, after.Name, after.Description));
        Assert.Equal(before.Dependencies, after.Dependencies);
    }

    [Fact]
    public async Task A_workspace_sees_why_each_module_works_or_not()
    {
        var workspace = await host.AddWorkspaceAsync("hr");
        var past = DateTimeOffset.UtcNow.AddDays(-1);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var plane = scope.ServiceProvider.GetRequiredService<ControlPlaneDBContext>();
            (await plane.TenantModules.SingleAsync(item => item.TenantId == workspace && item.ModuleKey == "hr")).ExpiresAt = past;
            await plane.SaveChangesAsync();
        }

        var modules = await TenantModulesAsync(workspace);

        Assert.Equal((TenantModuleState.Working, true), (modules["core"].State, modules["core"].IsEssential));
        Assert.Equal((TenantModuleState.Ended, null), (modules["hr"].State, modules["hr"].Problem));
        Assert.Equal((TenantModuleState.NotEnabled, null), (modules["accounting"].State, modules["accounting"].Problem));
        Assert.Equal((TenantModuleState.NotEnabled, "Enable these modules first: Accounting, Membership."), (modules["banking"].State, modules["banking"].Problem));
        Assert.Equal(["Accounting", "Membership"], modules["banking"].Dependencies);
    }

    [Fact]
    public async Task An_operator_can_set_move_and_clear_an_end_date_without_removing_the_module()
    {
        var workspace = await host.AddWorkspaceAsync();
        // Midnight in East Africa; PostgreSQL stores UTC only.
        var first = new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.FromHours(3));

        foreach (DateTimeOffset? end in new DateTimeOffset?[] { first, first.AddMonths(1), null })
        {
            Assert.True((await AssignAsync(workspace, "hr", end)).IsSuccess);
            var hr = (await TenantModulesAsync(workspace))["hr"];
            Assert.Equal((TenantModuleState.Working, end), (hr.State, hr.ExpiresAt));
        }

        Assert.False((await AssignAsync(workspace, "hr", null)).IsSuccess);
    }

    [Fact]
    public async Task A_new_role_template_becomes_a_role_in_workspaces_with_its_module()
    {
        var workspace = await host.AddWorkspaceAsync("accounting", "membership", "banking");
        var created = await SendAsync(new CreateRoleTemplateCommand(" Banking ", new CreateRoleTemplateRequest(
            " Branch Cashier ", "", ["banking-transactions.post", " MEMBERS.VIEW "], ["repayments.create", "members.view"])));

        Assert.True(created.IsSuccess, created.Message);
        Assert.Equal(["banking-transactions.post", "members.view"], created.Data!.PermissionKeys);
        Assert.Equal(["repayments.create"], created.Data.OptionalPermissionKeys);

        await GrantAsync(workspace);
        await using var scope = host.Scope(workspace);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var role = await iam.Roles.SingleAsync(item => item.Name == "Branch Cashier");
        Assert.Equal(created.Data.Key, role.TemplateKey);
        Assert.Equal(2, await iam.RoleClaims.CountAsync(claim => claim.RoleId == role.Id));
    }

    [Fact]
    public async Task An_optional_permission_withdrawn_from_the_template_is_not_granted_when_its_module_arrives()
    {
        var workspace = await host.AddWorkspaceAsync("accounting", "membership", "banking");
        var created = await SendAsync(new CreateRoleTemplateCommand("banking", new CreateRoleTemplateRequest(
            "Mobile Cashier", "", ["members.view"], ["repayments.create", "applications.view"])));
        Assert.True(created.IsSuccess, created.Message);
        await GrantAsync(workspace);

        var withdrawn = Request(created.Data!) with { OptionalPermissionKeys = ["applications.view"] };
        Assert.True((await SendAsync(new SaveCatalogueEntryCommand("banking", created.Data!.Id, withdrawn))).IsSuccess);
        Assert.True((await AssignAsync(workspace, "loans", null)).IsSuccess);
        await GrantAsync(workspace);

        await using var scope = host.Scope(workspace);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var role = await iam.Roles.SingleAsync(item => item.Name == "Mobile Cashier");
        Assert.Equal(["applications.view", "members.view"],
            await iam.RoleClaims.Where(claim => claim.RoleId == role.Id).Select(claim => claim.ClaimValue).OrderBy(key => key).ToListAsync());
    }

    [Theory]
    [InlineData("Tenant Administrator", "members.view", null, "built-in role")]
    [InlineData("Member", "members.view", null, "built-in role")]
    [InlineData("teller", "members.view", null, "Another role template has this name")]
    [InlineData("Helper", "applications.view", null, "belong to this module or one it needs")]
    [InlineData("Helper", "control_plane.view_tenants", null, "belong to this module or one it needs")]
    [InlineData("Helper", "members.view", "control_plane.manage_modules", "Optional permissions must be active")]
    [InlineData("Helper", "members.create", "members.approve", "can't have both")]
    public async Task A_role_template_that_would_weaken_control_is_refused(string title, string required, string? optional, string reason)
    {
        var response = await SendAsync(new CreateRoleTemplateCommand(
            "banking", new CreateRoleTemplateRequest(title, "", [required], optional is null ? [] : [optional])));

        Assert.False(response.IsSuccess);
        Assert.Contains(reason, response.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_changed_template_waits_for_each_workspace_to_apply_it()
    {
        var workspace = await host.AddWorkspaceAsync("hr");
        await GrantAsync(workspace);
        Assert.DoesNotContain(await ReviewsAsync(), review => review.TenantId == workspace);

        var entry = await EntryAsync("hr", "hr-officer");
        var request = Request(entry) with { PermissionKeys = [.. entry.PermissionKeys, "branches.view"] };
        Assert.True((await SendAsync(new SaveCatalogueEntryCommand("hr", entry.Id, request))).IsSuccess);

        // The sweep leaves an existing role alone.
        await GrantAsync(workspace);
        Assert.Equal(["HR Officer"], (await ReviewsAsync()).Single(review => review.TenantId == workspace).Roles);

        await using (var scope = host.Scope(workspace))
        {
            WorkspaceHost.SignIn(scope, [.. request.PermissionKeys!]);
            var applied = await scope.ServiceProvider.GetRequiredService<IRoleTemplates>()
                .ApplyAsync(new ApplyRoleTemplateRequest("hr-officer", "HR Officer", entry.Version + 1), CancellationToken.None);
            Assert.True(applied.IsSuccess, applied.Message);
        }

        Assert.DoesNotContain(await ReviewsAsync(), review => review.TenantId == workspace);

        // Someone who still has the earlier version open cannot overwrite the change.
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new SaveCatalogueEntryCommand("hr", entry.Id, request))).Error?.Type);
    }

    [Fact]
    public async Task Pages_and_permissions_every_workspace_needs_stay_on()
    {
        var page = await EntryAsync("iam", "admin-iam");
        Assert.False((await SendAsync(new SaveCatalogueEntryCommand("iam", page.Id, Request(page) with { IsActive = false }))).IsSuccess);

        var administrator = await EntryAsync("iam", "iam-administrator");
        Assert.False((await SendAsync(new SaveCatalogueEntryCommand("iam", administrator.Id, Request(administrator) with { PermissionKeys = [] }))).IsSuccess);

        var moved = await SendAsync(new SaveCatalogueEntryCommand("iam", page.Id, Request(page) with { Title = "People and access", DisplayOrder = 65 }));
        Assert.True(moved.IsSuccess, moved.Message);
        Assert.Equal(("People and access", 65, page.Path, page.PermissionKeys.Count),
            (moved.Data!.Title, moved.Data.DisplayOrder, moved.Data.Path, moved.Data.PermissionKeys.Count));

        // An entry is only reachable through its own module.
        Assert.False((await SendAsync(new SaveCatalogueEntryCommand("hr", page.Id, Request(moved.Data)))).IsSuccess);
    }

    [Fact]
    public async Task Every_seeded_entry_can_be_saved_as_it_is()
    {
        foreach (var module in await ModulesAsync())
        {
            foreach (var entry in (await SendAsync(new GetModuleCatalogueQuery(module.Key))).Data!.Where(entry => entry.Key != "iam-administrator"))
            {
                var command = new SaveCatalogueEntryCommand(module.Key, entry.Id, Request(entry));
                Assert.Empty((await new SaveCatalogueEntryCommandValidator().ValidateAsync(command)).Errors);
                if (!module.IsRetired) // Another test retires one.
                {
                    var saved = await SendAsync(command);
                    Assert.True(saved.IsSuccess, $"{entry.Key}: {saved.Message}");
                }
            }
        }

        var onModulePage = await EntryAsync("banking", "banking-savings-products");
        Assert.False((await SendAsync(new SaveCatalogueEntryCommand("banking", onModulePage.Id, Request(onModulePage) with { Placement = "Elsewhere" }))).IsSuccess);
    }

    [Fact]
    public async Task A_flag_switches_a_module_off_for_everyone_or_for_one_workspace()
    {
        var pilot = await host.AddWorkspaceAsync("payments");
        var other = await host.AddWorkspaceAsync("payments");

        Assert.False((await FlagAsync(pilot, false)).IsSuccess); // There is no platform default to override yet.
        Assert.True((await FlagAsync(Guid.Empty, false)).IsSuccess);
        Assert.True((await FlagAsync(pilot, true)).IsSuccess);

        Assert.Equal(TenantModuleState.Working, (await TenantModulesAsync(pilot))["payments"].State);
        Assert.Equal("Switched off by its feature flag.", (await TenantModulesAsync(other))["payments"].Problem);

        Assert.True((await FlagAsync(pilot, true, useDefault: true)).IsSuccess);
        Assert.Equal(TenantModuleState.Stopped, (await TenantModulesAsync(pilot))["payments"].State);
        Assert.Single((await SendAsync(new GetModuleFlagsQuery("payments"))).Data!);

        Assert.True((await FlagAsync(Guid.Empty, true)).IsSuccess);
        Assert.Equal(TenantModuleState.Working, (await TenantModulesAsync(other))["payments"].State);

        Assert.False((await FlagAsync(Guid.Empty, true, useDefault: true)).IsSuccess);
        Assert.False((await SendAsync(new SaveModuleFlagCommand("core", new SaveModuleFlagRequest(Guid.Empty, " Enabled ", "Core", false)))).IsSuccess);
    }

    [Fact]
    public async Task An_entry_can_only_follow_a_flag_its_module_has()
    {
        var page = (await SendAsync(new GetModuleCatalogueQuery("hr"))).Data!.First(entry => entry.Kind == "Page");
        var request = Request(page) with { FeatureFlag = "new-look" };

        Assert.False((await SendAsync(new SaveCatalogueEntryCommand("hr", page.Id, request))).IsSuccess);
        Assert.True((await SendAsync(new SaveModuleFlagCommand("hr", new SaveModuleFlagRequest(Guid.Empty, "new-look", "New look", true)))).IsSuccess);
        Assert.Equal("new-look", (await SendAsync(new SaveCatalogueEntryCommand("hr", page.Id, request))).Data?.FeatureFlag);
    }

    private Task<AppResponse<bool>> FlagAsync(Guid workspace, bool enabled, bool useDefault = false)
        => SendAsync(new SaveModuleFlagCommand("payments", new SaveModuleFlagRequest(workspace, "enabled", "Payments", enabled, useDefault)));

    private static SaveCatalogueEntryRequest Request(CatalogueEntryResponse entry) => new(
        entry.Title, entry.Description, entry.IsActive, entry.Version, entry.FeatureFlag, entry.Icon, entry.Placement,
        entry.DisplayOrder, entry.ShowInNavigation, entry.PermissionKeys, entry.OptionalPermissionKeys);

    private async Task<CatalogueEntryResponse> EntryAsync(string module, string key)
        => (await SendAsync(new GetModuleCatalogueQuery(module))).Data!.Single(entry => entry.Key == key);

    private async Task<IReadOnlyList<ModuleResponse>> ModulesAsync() => (await SendAsync(new GetModulesQuery())).Data!;

    private async Task<Dictionary<string, TenantModuleResponse>> TenantModulesAsync(Guid workspace)
        => (await SendAsync(new GetTenantModulesQuery(workspace))).Data!.ToDictionary(module => module.Key, StringComparer.Ordinal);

    private async Task<IReadOnlyList<RoleTemplateReviewResponse>> ReviewsAsync() => (await SendAsync(new GetRoleTemplateReviewsQuery())).Data!;

    private async Task ChangeAsync(string module, ModuleLifecycleAction action)
    {
        var response = await TryChangeAsync(module, action);
        Assert.True(response.IsSuccess, response.Message);
    }

    private async Task<AppResponse<bool>> TryChangeAsync(string module, ModuleLifecycleAction action)
        => await SendAsync(new ChangeModuleLifecycleCommand((await ModulesAsync()).Single(item => item.Key == module).Id, action));

    private async Task<AppResponse<TenantResponse>> AssignAsync(Guid workspace, string module, DateTimeOffset? expiresAt)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await ActivatorUtilities.CreateInstance<AddTenantModuleCommandHandler>(scope.ServiceProvider)
            .Handle(new AddTenantModuleCommand(workspace, new AddTenantModuleRequest { ModuleKey = module, ExpiresAt = expiresAt }), CancellationToken.None);
    }

    private async Task GrantAsync(Guid workspace)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IWorkspaceAdministratorAccess>().GrantAvailableAsync(workspace, CancellationToken.None);
    }

    /// <summary>Runs the request's own handler in a new scope, as one API call does.</summary>
    private async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        var contract = typeof(IRequestHandler<,>).MakeGenericType(request.GetType(), typeof(TResponse));
        var handler = request.GetType().Assembly.GetTypes().Single(type => type.IsClass && contract.IsAssignableFrom(type));
        await using var scope = host.Services.CreateAsyncScope();
        var instance = ActivatorUtilities.CreateInstance(scope.ServiceProvider, handler);
        return await (Task<TResponse>)contract.GetMethod("Handle")!.Invoke(instance, [request, CancellationToken.None])!;
    }
}
