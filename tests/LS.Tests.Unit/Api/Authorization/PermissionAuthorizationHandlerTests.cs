using System.Security.Claims;
using LS.Api.Common.Authorization;
using LS.Infrastructure.Configuration;
using LS.Tests.Unit.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace LS.Tests.Unit.Api.Authorization;

public sealed class PermissionAuthorizationHandlerTests
{
    private readonly FixedModulePolicy _policy = new(["core", "iam"], ("users.edit", "iam"), ("applications.view", "loans"));

    [Theory]
    [InlineData("users.edit")]
    [InlineData("Users.Edit")]
    public async Task A_user_with_the_permission_is_allowed(string held) => Assert.True(await AuthorizeAsync("users.edit", Permission(held)));

    [Fact]
    public async Task A_user_without_the_permission_is_refused_without_reading_the_modules()
    {
        Assert.False(await AuthorizeAsync("users.edit", Permission("users.view")));
        Assert.Equal(0, _policy.Calls);
    }

    [Theory]
    [InlineData("Tenant Administrator")]
    [InlineData("System Administrator")]
    public async Task An_administrator_role_allows_nothing_by_itself(string role)
    {
        Assert.False(await AuthorizeAsync("users.edit", new Claim(ClaimTypes.Role, role)));
        Assert.True(await AuthorizeAsync("users.edit", new Claim(ClaimTypes.Role, role), Permission("users.edit")));
    }

    [Fact]
    public async Task A_permission_works_only_while_its_module_is_enabled()
    {
        Assert.False(await AuthorizeAsync("applications.view", Permission("applications.view")));

        _policy.Modules.Add("loans");

        Assert.True(await AuthorizeAsync("applications.view", Permission("applications.view")));
    }

    [Theory]
    [InlineData("users.edit", true)]
    [InlineData("roles.edit", true)]
    [InlineData("users.view", false)]
    public async Task Any_one_of_several_permissions_is_enough(string held, bool allowed)
    {
        var policy = new FixedModulePolicy(["iam"], ("users.edit", "iam"), ("roles.edit", "iam"));
        var user = new ClaimsPrincipal(new ClaimsIdentity([Permission(held)], authenticationType: "Test"));
        var provider = new PermissionAuthorizationPolicyProvider(Options.Create(new AuthorizationOptions()));
        var built = await provider.GetPolicyAsync(new RequirePermissionAttribute("users.edit", "roles.edit").Policy!);
        var context = new AuthorizationHandlerContext(built!.Requirements.OfType<PermissionRequirement>(), user, resource: null);

        await new PermissionAuthorizationHandler(Options.Create(new OrgSettings()), policy).HandleAsync(context);

        Assert.Equal(allowed, context.HasSucceeded);
    }

    private static Claim Permission(string key) => new(PermissionAuthorizationConstants.ClaimType, key);

    private async Task<bool> AuthorizeAsync(string permission, params Claim[] claims)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test"));
        var context = new AuthorizationHandlerContext([new PermissionRequirement(permission)], user, resource: null);
        await new PermissionAuthorizationHandler(Options.Create(new OrgSettings()), _policy).HandleAsync(context);
        return context.HasSucceeded;
    }
}
