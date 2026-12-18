using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Middleware;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Application.Features.IAM.Menus;
using LS.Application.Features.IAM.Menus.Queries;
using LS.Application.Features.IAM.ReferenceData;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.ControlPlane.Modules;
using LS.SharedKernel.Features.IAM.Menus.Dtos;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>
/// For each module: switching it off refuses its API and hides its menus, together with the modules that need it, and
/// touches nothing else. Requests use the app's own routes, permission checks and module middleware, up to the action.
/// </summary>
public sealed class ModuleSwitchOffTests_PostgreSql(WorkspaceHost host) : IClassFixture<WorkspaceHost>
{
    private static readonly string[] Optional =
        [.. DeployedModuleManifest.Modules.Except(DeployedModuleManifest.EssentialModules, StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>What stops with each module. Written out, so a changed dependency has to be changed here on purpose.</summary>
    public static TheoryData<string, string[]> Stops => new()
    {
        { "accounting", ["accounting", "banking", "checkoff", "cutover", "loans"] },
        { "banking", ["banking", "checkoff", "cutover", "loans"] },
        { "checkoff", ["checkoff"] },
        { "cutover", ["cutover"] },
        { "hr", ["hr"] },
        { "loans", ["checkoff", "cutover", "loans"] },
        { "membership", ["banking", "checkoff", "cutover", "loans", "membership"] },
        { "payments", ["payments"] },
        { "showcase", ["showcase"] }
    };

    [Fact]
    public void Every_optional_module_is_covered()
        => Assert.Equal(Optional, Stops.Select(row => (string)row[0]).Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Stops))]
    public async Task A_module_that_is_off_refuses_its_api_and_hides_its_menus(string module, string[] stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        var workspace = await host.AddWorkspaceAsync(Optional);
        var permissions = await EveryPermissionAsync();
        var before = await ApiAsync(workspace, permissions);
        var menusBefore = await MenusAsync(workspace, permissions);

        // With everything on, each request passes the checks and reaches its own action.
        Assert.Empty(before.Where(call => call.Status != StatusCodes.Status200OK).Select(call => $"{call.Status} {call.Endpoint}"));

        Action<TenantModule>[] waysToStop = [assignment => assignment.IsActive = false, assignment => assignment.ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1)];
        foreach (var stop in waysToStop)
        {
            await ChangeAsync(workspace, module, stop);

            var after = await ApiAsync(workspace, permissions);
            Assert.Equal(
                before.Select(call => $"{(stops.Contains(call.Module, StringComparer.Ordinal) ? StatusCodes.Status403Forbidden : StatusCodes.Status200OK)} {call.Endpoint}"),
                after.Select(call => $"{call.Status} {call.Endpoint}"));
            Assert.Equal(
                menusBefore.Where(menu => !stops.Contains(menu.Module, StringComparer.Ordinal)),
                await MenusAsync(workspace, permissions));

            await ChangeAsync(workspace, module, static assignment =>
            {
                assignment.IsActive = true;
                assignment.ExpiresAt = null;
            });
            Assert.Equal(menusBefore, await MenusAsync(workspace, permissions));
        }
    }

    /// <summary>The showcase has only pages, which PageAccessTests covers. Any other module must have something to refuse or hide.</summary>
    [Fact]
    public async Task Every_module_but_the_showcase_has_an_api_or_a_menu_to_switch_off()
    {
        var workspace = await host.AddWorkspaceAsync(Optional);
        var permissions = await EveryPermissionAsync();

        var covered = (await ApiAsync(workspace, permissions)).Select(call => call.Module)
            .Union((await MenusAsync(workspace, permissions)).Select(menu => menu.Module), StringComparer.Ordinal);

        Assert.Equal(["showcase"], Optional.Except(covered, StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_teller_takes_repayments_only_while_loans_is_on_and_nobody_reapplies_the_role()
    {
        var workspace = await host.AddWorkspaceAsync(Optional);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IWorkspaceAdministratorAccess>().GrantAvailableAsync(workspace, CancellationToken.None);
        }

        var teller = await PermissionsOfRoleAsync(workspace, "Teller");

        async Task<int> TakeRepaymentAsync()
            => (await ApiAsync(workspace, teller)).Single(call => call.Permission == "repayments.create").Status;

        Assert.Equal(StatusCodes.Status200OK, await TakeRepaymentAsync());

        await ChangeAsync(workspace, "loans", static assignment => assignment.IsActive = false);
        Assert.Equal(StatusCodes.Status403Forbidden, await TakeRepaymentAsync());

        await ChangeAsync(workspace, "loans", static assignment => assignment.IsActive = true);
        Assert.Equal(StatusCodes.Status200OK, await TakeRepaymentAsync());
        Assert.Equal(teller, await PermissionsOfRoleAsync(workspace, "Teller"));
    }

    /// <summary>Calls every action that belongs to a module as someone who holds <paramref name="permissions"/>.</summary>
    private async Task<IReadOnlyList<Call>> ApiAsync(Guid workspace, string[] permissions)
    {
        await using var scope = host.Scope(workspace);
        var access = await scope.ServiceProvider.GetRequiredService<IEffectiveModulePolicy>().GetAsync();
        var policy = Substitute.For<IEffectiveModulePolicy>();
        policy.GetAsync(Arg.Any<CancellationToken>()).Returns(access);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(RequireModuleAttribute).Assembly);
        builder.Services.AddApiVersioning(static options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
        });
        builder.Services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
        builder.Services.AddAuthorization(static options =>
            options.AddPolicy(MemberSelfServiceAttribute.PolicyName, static member => member.RequireAuthenticatedUser()));
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionAuthorizationPolicyProvider>();
        builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        builder.Services.AddSingleton(policy);

        await using var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<ModuleAvailabilityMiddleware>();
        app.Use(static (HttpContext context, RequestDelegate _) => context.Response.WriteAsync(context.GetEndpoint()!.DisplayName!));
        app.MapControllers();
        await app.StartAsync();

        var calls = new List<Call>();
        foreach (var endpoint in app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            if (endpoint.Metadata.GetMetadata<RequireModuleAttribute>()?.ModuleKey is not { } module)
            {
                continue;
            }

            foreach (var method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods)
            {
                var response = await app.GetTestServer().SendAsync(context =>
                {
                    context.Request.Method = method;
                    context.Request.Path = PathOf(endpoint);
                    context.Request.Headers["X-Test-Permissions"] = string.Join(',', permissions);
                });
                if (response.Response.StatusCode == StatusCodes.Status200OK)
                {
                    using var reader = new StreamReader(response.Response.Body);
                    Assert.Equal(endpoint.DisplayName, await reader.ReadToEndAsync());
                }

                calls.Add(new Call(module, $"{method} {endpoint.DisplayName}", response.Response.StatusCode,
                    endpoint.Metadata.GetMetadata<RequirePermissionAttribute>()?.Policy?[PermissionAuthorizationConstants.PolicyPrefix.Length..]));
            }
        }

        Assert.NotEmpty(calls);
        return calls;
    }

    private static string PathOf(RouteEndpoint endpoint)
    {
        var segments = endpoint.RoutePattern.PathSegments.Select(segment => string.Concat(segment.Parts.Select(part => part switch
        {
            Microsoft.AspNetCore.Routing.Patterns.RoutePatternLiteralPart literal => literal.Content,
            Microsoft.AspNetCore.Routing.Patterns.RoutePatternSeparatorPart separator => separator.Content,
            Microsoft.AspNetCore.Routing.Patterns.RoutePatternParameterPart parameter => parameter.ParameterPolicies.Any(rule => rule.Content == "int")
                ? "2026"
                : parameter.Name == "version" ? "1" : "0194f700-0000-7000-8000-0000000000ff",
            _ => throw new NotSupportedException(part.ToString())
        })));
        return "/" + string.Join('/', segments);
    }

    private async Task<IReadOnlyList<(string Url, string Module)>> MenusAsync(Guid workspace, string[] permissions)
    {
        await using var scope = host.Scope(workspace);
        var policy = scope.ServiceProvider.GetRequiredService<IEffectiveModulePolicy>();
        var navigation = new EffectiveNavigation(
            scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>(), policy, Substitute.For<IWorkspaceReferenceData>());
        var placements = (await policy.GetAsync()).Catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Page)
            .Select(entry => entry.Placement).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        var handler = new GetNavigationMenusQueryHandler(navigation, policy, NullLogger<GetNavigationMenusQueryHandler>.Instance);

        var menus = new List<(string, string)>();
        foreach (var placement in placements)
        {
            var shown = (await handler.Handle(new GetNavigationMenusQuery(placement, permissions, "user"), CancellationToken.None)).Data!;
            menus.AddRange(shown.SelectMany(WithChildren).Select(menu => (menu.Url, ModulePageBindings.Owner(menu.Url)!)));
        }

        Assert.NotEmpty(menus);
        return menus;

        static IEnumerable<MenuResponse> WithChildren(MenuResponse menu) => menu.Children.SelectMany(WithChildren).Prepend(menu);
    }

    private async Task<string[]> EveryPermissionAsync()
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ControlPlaneDBContext>().ModuleCatalogue
            .Where(entry => entry.Kind == ModuleCatalogueKind.Permission).Select(entry => entry.Key).ToArrayAsync();
    }

    private async Task<string[]> PermissionsOfRoleAsync(Guid workspace, string name)
    {
        await using var scope = host.Scope(workspace);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var role = await iam.Roles.SingleAsync(item => item.Name == name);
        return await iam.RoleClaims.Where(claim => claim.RoleId == role.Id && claim.ClaimType == "permission")
            .Select(claim => claim.ClaimValue!).OrderBy(key => key).ToArrayAsync();
    }

    private async Task ChangeAsync(Guid workspace, string module, Action<TenantModule> change)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var plane = scope.ServiceProvider.GetRequiredService<ControlPlaneDBContext>();
        change(await plane.TenantModules.SingleAsync(item => item.TenantId == workspace && item.ModuleKey == module));
        await plane.SaveChangesAsync();
    }

    private sealed record Call(string Module, string Endpoint, int Status, string? Permission);
}
