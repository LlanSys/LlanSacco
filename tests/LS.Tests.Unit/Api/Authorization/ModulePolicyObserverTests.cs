using System.Security.Claims;
using LS.Api.Common.Authorization;
using LS.Application.Features.ControlPlane.Modules;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Infrastructure.Configuration;
using LS.SharedKernel.Features.ControlPlane;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LS.Tests.Unit.Api.Authorization;

/// <summary>Until modules are enforced, a request that enforcement would refuse is logged and still allowed.</summary>
public sealed class ModulePolicyObserverTests
{
    private readonly List<string> _log = [];
    private readonly Policy _policy = new();

    [Fact]
    public async Task An_administrator_without_the_permission_is_allowed_and_logged()
    {
        Assert.True(await AuthorizeAsync("members.view", Role("Tenant Administrator")));

        Assert.Contains("members.view, but the user does not hold it", Assert.Single(_log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_permission_of_an_unavailable_module_is_allowed_and_logged()
    {
        Assert.True(await AuthorizeAsync("loans.view", Permission("loans.view")));

        Assert.Contains("loans.view, but its module is not available", Assert.Single(_log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nothing_is_logged_for_a_request_enforcement_would_also_allow()
    {
        Assert.True(await AuthorizeAsync("members.view", Role("Tenant Administrator"), Permission("Members.View")));

        Assert.Empty(_log);
    }

    [Fact]
    public async Task Refused_and_platform_requests_are_left_alone()
    {
        Assert.False(await AuthorizeAsync("members.view"));
        Assert.False(await AuthorizeAsync(PlatformPermissions.ViewTenants, Role("Tenant Administrator")));

        Assert.Empty(_log);
        Assert.Equal(0, _policy.Calls);
    }

    [Fact]
    public async Task A_policy_that_cannot_be_read_does_not_affect_the_request()
    {
        _policy.Failure = new InvalidOperationException("Database unavailable.");

        Assert.True(await AuthorizeAsync("members.view", Permission("members.view")));

        Assert.Contains("could not be evaluated", Assert.Single(_log), StringComparison.Ordinal);
    }

    private async Task<bool> AuthorizeAsync(string permission, params Claim[] claims)
    {
        var context = new AuthorizationHandlerContext(
            [new PermissionRequirement(permission)], new ClaimsPrincipal(new ClaimsIdentity(claims, "test")), null);
        await new PermissionAuthorizationHandler(Options.Create(new OrgSettings())).HandleAsync(context);
        await new ModulePolicyObserver(_policy, new ListLogger(_log)).HandleAsync(context);
        return context.HasSucceeded;
    }

    private static Claim Role(string name) => new(ClaimTypes.Role, name);

    private static Claim Permission(string key) => new("permission", key);

    private sealed class Policy : IEffectiveModulePolicy
    {
        public int Calls { get; private set; }
        public Exception? Failure { get; set; }

        public Task<EffectiveModuleAccess> GetAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Failure is not null
                ? Task.FromException<EffectiveModuleAccess>(Failure)
                : Task.FromResult(new EffectiveModuleAccess
                {
                    Modules = new HashSet<string>(["core", "iam", "membership"], StringComparer.OrdinalIgnoreCase),
                    Catalogue = [Entry("membership", "members.view"), Entry("loans", "loans.view")],
                    EnabledFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                });
        }

        public Task<EffectiveModuleAccess> PreviewAsync(string moduleKey, CancellationToken cancellationToken = default) => GetAsync(cancellationToken);

        private static ModuleCatalogueEntry Entry(string module, string key)
            => new() { ModuleKey = module, Key = key, Title = key, Kind = ModuleCatalogueKind.Permission, CreatedBy = "test" };
    }

    private sealed class ListLogger(List<string> lines) : ILogger<ModulePolicyObserver>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => lines.Add(formatter(state, exception));
    }
}
