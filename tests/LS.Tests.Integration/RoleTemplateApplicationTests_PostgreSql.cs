using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Application.Features.IAM.Permissions.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Integration;

/// <summary>An administrator reviews a role template and applies it to a role of their own workspace.</summary>
public sealed class RoleTemplateApplicationTests_PostgreSql(WorkspaceHost host) : IClassFixture<WorkspaceHost>
{
    [Fact]
    public async Task Applying_a_template_to_a_linked_role_adds_what_it_lacks_and_keeps_the_rest()
    {
        var workspace = await WorkspaceAsync(new AppRole { Name = "HR Officer", TemplateKey = "hr-officer", ModuleKey = "hr" }, "employees.view", "roles.view");
        var review = Assert.Single((await TemplateAsync(workspace, "hr-officer")).Roles);
        Assert.Equal(("HR Officer", 0, 7), (review.RoleName, review.AppliedVersion, review.MissingPermissions.Count));

        var applied = await ApplyAsync(workspace, "hr-officer", " hr officer ");

        Assert.True(applied.IsSuccess, applied.Error?.Message);
        var role = await RoleAsync(workspace, "HR Officer");
        Assert.Equal(1, role.Version);
        Assert.Equal(9, role.Permissions.Length);
        Assert.Contains("roles.view", role.Permissions);
        review = Assert.Single((await TemplateAsync(workspace, "hr-officer")).Roles);
        Assert.Equal((1, 0), (review.AppliedVersion, review.MissingPermissions.Count));

        // Repeating it changes nothing.
        Assert.True((await ApplyAsync(workspace, "hr-officer", "HR Officer")).IsSuccess);
        Assert.Equal(role.Permissions, (await RoleAsync(workspace, "HR Officer")).Permissions);
    }

    [Fact]
    public async Task A_template_can_make_another_role_and_bring_back_its_deleted_one()
    {
        var workspace = await WorkspaceAsync(new AppRole { Name = "Payroll Officer", TemplateKey = "payroll-officer", ModuleKey = "hr", IsDeleted = true });

        Assert.True((await ApplyAsync(workspace, "payroll-officer", "Nakuru Payroll")).IsSuccess);
        Assert.True((await ApplyAsync(workspace, "payroll-officer", "Payroll Officer")).IsSuccess);

        Assert.Equal(["employees.view", "hr.payroll.run", "hr.payroll.view"], (await RoleAsync(workspace, "Nakuru Payroll")).Permissions);
        Assert.Equal(["employees.view", "hr.payroll.run", "hr.payroll.view"], (await RoleAsync(workspace, "Payroll Officer")).Permissions);
        Assert.Equal(["Nakuru Payroll", "Payroll Officer"], (await TemplateAsync(workspace, "payroll-officer")).Roles.Select(role => role.RoleName));
    }

    [Theory]
    [InlineData("payroll-officer", "Member", 1)]
    [InlineData("payroll-officer", " tenant administrator ", 1)]
    [InlineData("payroll-officer", "System Administrator", 1)]
    [InlineData("payroll-officer", "Library", 1)]
    [InlineData("payroll-officer", "HR Officer", 1)]
    [InlineData("payroll-officer", "Payroll", 2)]
    [InlineData("teller", "Teller", 1)]
    [InlineData("not-a-template", "Payroll", 1)]
    public async Task A_template_is_refused(string template, string roleName, int version)
    {
        var workspace = await WorkspaceAsync(new AppRole { Name = "Library" }, "roles.view");
        var before = await RoleNamesAsync(workspace);

        Assert.False((await ApplyAsync(workspace, template, roleName, version)).IsSuccess);

        Assert.Equal(before, await RoleNamesAsync(workspace));
        Assert.Equal(["roles.view"], (await RoleAsync(workspace, "Library")).Permissions);
        Assert.Empty((await RoleAsync(workspace, "Member")).Permissions);
    }

    [Fact]
    public async Task Nobody_can_give_a_role_permissions_they_do_not_hold()
    {
        var workspace = await WorkspaceAsync(new AppRole { Name = "Library" });

        var refused = await ApplyAsync(workspace, "payroll-officer", "Payroll", actor: ["roles.create", "roles.manage_permissions", "employees.view"]);

        Assert.Equal(ErrorType.Forbidden, refused.Error?.Type);
        Assert.DoesNotContain("Payroll", await RoleNamesAsync(workspace));
    }

    [Fact]
    public async Task Templates_of_modules_that_are_off_are_not_offered_and_waiting_permissions_are_shown()
    {
        var workspace = await host.AddWorkspaceAsync("accounting", "membership", "banking");
        await GrantAsync(workspace);

        var templates = await TemplatesAsync(workspace);

        Assert.DoesNotContain(templates, template => template.Key is "credit-officer" or "hr-officer" or "iam-administrator");
        var teller = templates.Single(template => template.Key == "teller");
        Assert.Equal((4, 1), (teller.Permissions.Count, teller.LaterPermissions.Count));
        Assert.Empty(Assert.Single(teller.Roles).MissingPermissions);
    }

    private async Task<Guid> WorkspaceAsync(AppRole role, params string[] permissions)
    {
        var workspace = await host.AddWorkspaceAsync("hr");

        await using (var scope = host.Scope(workspace))
        {
            role.TenantId = workspace;
            Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>().CreateAsync(role)).Succeeded);
            var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
            iam.RoleClaims.AddRange(permissions.Select(key => new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = "permission", ClaimValue = key }));
            await iam.SaveChangesAsync();
        }

        await GrantAsync(workspace);
        return workspace;
    }

    private async Task GrantAsync(Guid workspace)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IWorkspaceAdministratorAccess>().GrantAvailableAsync(workspace, CancellationToken.None);
    }

    private async Task<AppResponse<AdminRoleListResponse>> ApplyAsync(Guid workspace, string template, string roleName, int version = 1, string[]? actor = null)
    {
        var held = actor ?? (await RoleAsync(workspace, "Tenant Administrator")).Permissions;
        await using var scope = host.Scope(workspace);
        WorkspaceHost.SignIn(scope, held);
        return await scope.ServiceProvider.GetRequiredService<IRoleTemplates>()
            .ApplyAsync(new ApplyRoleTemplateRequest(template, roleName, version), CancellationToken.None);
    }

    private async Task<IReadOnlyList<RoleTemplateResponse>> TemplatesAsync(Guid workspace)
    {
        await using var scope = host.Scope(workspace);
        return await scope.ServiceProvider.GetRequiredService<IRoleTemplates>().ListAsync(CancellationToken.None);
    }

    private async Task<RoleTemplateResponse> TemplateAsync(Guid workspace, string key)
        => (await TemplatesAsync(workspace)).Single(template => template.Key == key);

    private async Task<string[]> RoleNamesAsync(Guid workspace)
    {
        await using var scope = host.Scope(workspace);
        var names = await scope.ServiceProvider.GetRequiredService<IamDBContext>().Roles.Select(role => role.Name!).ToArrayAsync();
        return [.. names.Order(StringComparer.Ordinal)];
    }

    private async Task<(int Version, string[] Permissions)> RoleAsync(Guid workspace, string name)
    {
        await using var scope = host.Scope(workspace);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var role = await iam.Roles.SingleAsync(item => item.Name == name);
        var keys = await iam.RoleClaims.Where(claim => claim.RoleId == role.Id).Select(claim => claim.ClaimValue!).ToArrayAsync();
        return (role.TemplateVersion, [.. keys.Order(StringComparer.Ordinal)]);
    }
}
