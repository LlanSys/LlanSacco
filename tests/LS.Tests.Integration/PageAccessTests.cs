extern alias Blazor;

using Blazor::LS.UI.Blazor.Components.Security;
using LS.Api.Common.Authorization;
using LS.Api.Features.Accounting.Controllers;
using LS.Api.Features.Banking.Reversals.Controllers;
using LS.Api.Features.CheckOff.Controllers;
using LS.Api.Features.Loans.Reversals.Controllers;
using LS.Api.Features.Membership.Controllers;
using LS.SharedKernel.Features.ControlPlane.Modules;
using LS.SharedKernel.Features.IAM.Menus;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Security.Claims;

namespace LS.Tests.Integration;

/// <summary>Menus follow <see cref="PageAccess"/>, so each page must open to exactly the users its rule names.</summary>
public sealed class PageAccessTests
{
    /// <summary>Pages any visitor or signed-in user may open. Add a page here only when it shows no workspace data.</summary>
    private static readonly HashSet<string> OpenPages = new(StringComparer.Ordinal)
    {
        "/",
        "/Error",
        "/not-found",
        "/counter",
        "/billing",
        "/dashboard",
        "/profile",
        "/payments/cancel",
        "/payments/success",
        "/iam/forgot-password",
        "/iam/reset-password",
        "/iam/security",
        "/iam/sign-in",
        "/iam/sign-in-binding",
        "/iam/sso-callback",
        "/iam/verify-2fa",
        // Member self-service: the API limits each to the signed-in member.
        "/loans/my-guarantees",
        "/membership/guarantors/nominate",
        "/membership/guarantors/requests",
        // Platform pages: ControlPlaneLayout and PlatformAccess decide.
        "/control-panel",
        "/control-panel/impersonation",
        "/control-panel/modules",
        "/control-panel/modules/{ModuleKey}",
        "/control-panel/stamps",
        "/control-panel/tenants",
    };

    /// <summary>Pages opened from a list, not from a menu. They name their permission themselves.</summary>
    private static readonly HashSet<string> DetailPages = new(StringComparer.Ordinal)
    {
        "/checkoff/batches/{BatchId:guid}", "/checkoff/employers/{EmployerId:guid}", "/hr/payroll/{Id:guid}", "/loans/applications/{LoanId:guid}", "/loans/applications/{LoanId:guid}/guarantees",
    };

    private static readonly (string Route, AuthorizeAttribute[] Policies)[] Pages =
    [
        .. typeof(SaccoOperationPolicies).Assembly.GetTypes()
            .SelectMany(static type => type.GetCustomAttributes<RouteAttribute>()
                .Select(route => (route.Template, type.GetCustomAttributes<AuthorizeAttribute>().ToArray())))
    ];

    [Fact]
    public void Every_page_has_a_rule_or_is_meant_to_be_open()
    {
        var ruled = PageAccess.Routes.ToHashSet(StringComparer.Ordinal);

        Assert.Empty(Pages.Select(static page => page.Route)
            .Where(route => !ruled.Contains(route) && !OpenPages.Contains(route) && !DetailPages.Contains(route)));

        Assert.Empty(ruled.Except(Pages.Select(static page => page.Route), StringComparer.Ordinal));
        Assert.All(
            Pages.Where(static page => DetailPages.Contains(page.Route)),
            static page => Assert.Contains(page.Policies, static policy => policy.Policy is not null));
    }

    [Fact]
    public async Task Each_page_opens_to_exactly_the_users_its_menu_is_shown_to()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization(SaccoOperationPolicies.Configure);
        await using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();

        async Task<bool> OpensAsync(AuthorizeAttribute[] policies, IEnumerable<string> permissions)
        {
            var user = new ClaimsPrincipal(new ClaimsIdentity(permissions.Select(static key => new Claim("permission", key)), "test"));

            foreach (var policy in policies)
            {
                if (policy.Policy is not { } name || !(await authorization.AuthorizeAsync(user, name)).Succeeded)
                {
                    return false;
                }
            }

            return policies.Length > 0;
        }

        foreach (var (route, policies) in Pages.Where(static page => PageAccess.Alternatives(page.Route) is not null))
        {
            Assert.False(await OpensAsync(policies, ["unrelated.view"]), $"{route} opens without a permission.");

            foreach (var alternative in PageAccess.Alternatives(route)!)
            {
                Assert.True(await OpensAsync(policies, alternative), $"{route} refuses {string.Join(", ", alternative)}.");

                foreach (var missing in alternative)
                {
                    var rest = alternative.Where(key => key != missing).ToArray();
                    Assert.Equal(PageAccess.CanOpen(route, rest), await OpensAsync(policies, rest));
                }
            }
        }
    }

    /// <summary>A page without a permission rule would otherwise open in a workspace that does not have its module.</summary>
    [Fact]
    public void Open_pages_of_optional_modules_name_their_module()
    {
        // Providers send people back here after a payment that has already been made.
        string[] afterPayment = ["/payments/cancel", "/payments/success"];
        var expected = OpenPages.Except(afterPayment, StringComparer.Ordinal)
            .Where(static route => DeployedModuleManifest.Pages.TryGetValue(route, out var module) && module is not ("core" or "iam"))
            .Select(static route => $"{route}: {DeployedModuleManifest.Pages[route]}");

        var actual = Pages.SelectMany(static page => page.Policies.OfType<RequireModuleAccessAttribute>()
            .Select(attribute => $"{page.Route}: {attribute.ModuleKey}"));

        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_module_page_opens_only_where_the_module_is_enabled()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization(SaccoOperationPolicies.Configure);
        await using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var policy = RequireModuleAccessAttribute.PolicyFor("loans");
        static ClaimsPrincipal With(string module) => new(new ClaimsIdentity([new Claim(RequireModuleAccessAttribute.ClaimType, module)], "test"));

        Assert.True((await authorization.AuthorizeAsync(With("loans"), policy)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(With("membership"), policy)).Succeeded);
        Assert.Throws<ArgumentException>(static () => RequireModuleAccessAttribute.PolicyFor("library"));
    }

    [Fact]
    public void A_page_attribute_names_its_own_route()
    {
        var mismatched = typeof(SaccoOperationPolicies).Assembly.GetTypes()
            .Where(static type => type.GetCustomAttribute<RequirePageAccessAttribute>() is { } attribute
                && type.GetCustomAttributes<RouteAttribute>().All(route => route.Template != attribute.Route))
            .Select(static type => type.Name);

        Assert.Empty(mismatched);
    }

    [Theory]
    [InlineData("/accounting/trial-balance", typeof(FinanceController), nameof(FinanceController.GetTrialBalance))]
    [InlineData("/accounting/income-statement", typeof(FinanceController), nameof(FinanceController.GetIncomeStatement))]
    [InlineData("/accounting/balance-sheet", typeof(FinanceController), nameof(FinanceController.GetBalanceSheet))]
    [InlineData("/accounting/chart-of-accounts", typeof(FinanceController), nameof(FinanceController.GetAccounts))]
    [InlineData("/accounting/journal-entry", typeof(FinanceController), nameof(FinanceController.GetAccounts))]
    [InlineData("/accounting/journal-entry", typeof(FinanceController), nameof(FinanceController.PostJournal))]
    [InlineData("/accounting/journals", typeof(FinanceController), nameof(FinanceController.GetJournalRegister))]
    [InlineData("/accounting/journals", typeof(FinanceController), nameof(FinanceController.GetRegisterBranches))]
    [InlineData("/accounting/journals/mine", typeof(FinanceController), nameof(FinanceController.GetMySubmittedJournals))]
    [InlineData("/accounting/journals/pending", typeof(FinanceController), nameof(FinanceController.GetPendingJournals))]
    [InlineData("/accounting/approval-policy", typeof(FinanceController), nameof(FinanceController.GetJournalApprovalPolicy))]
    [InlineData("/banking/transactions", typeof(BankingReversalsController), nameof(BankingReversalsController.GetTransactions))]
    [InlineData("/banking/reversals", typeof(BankingReversalsController), nameof(BankingReversalsController.GetReversals))]
    [InlineData("/checkoff/employers", typeof(CheckOffController), nameof(CheckOffController.GetEmployers))]
    [InlineData("/checkoff/reversals", typeof(CheckoffReversalsController), nameof(CheckoffReversalsController.GetReversals))]
    [InlineData("/loans/transactions", typeof(LoanReversalsController), nameof(LoanReversalsController.GetTransactions))]
    [InlineData("/loans/reversals", typeof(LoanReversalsController), nameof(LoanReversalsController.GetReversals))]
    [InlineData("/membership/list", typeof(MembersController), nameof(MembersController.GetMembers))]
    [InlineData("/membership/members/{Id:guid}", typeof(MembersController), nameof(MembersController.GetMember))]
    [InlineData("/membership/onboarding", typeof(MembersController), nameof(MembersController.OnboardMember))]
    [InlineData("/membership/pending-approvals", typeof(MembersController), nameof(MembersController.GetPendingMembers))]
    public void A_page_asks_for_the_permission_its_data_needs(string route, Type controller, string action)
    {
        var needed = controller.GetMethod(action)!.GetCustomAttribute<RequirePermissionAttribute>()!.Permissions;

        Assert.All(PageAccess.Alternatives(route)!, alternative => Assert.NotEmpty(needed.Intersect(alternative, StringComparer.Ordinal)));
    }
}
