extern alias Blazor;

using Blazor::LS.UI.Blazor.Components.Security;
using LS.Api.Common.Authorization;
using LS.Api.Features.Accounting.Controllers;
using LS.Api.Features.Banking.Savings.Controllers;
using LS.Api.Features.CheckOff.Controllers;
using LS.Api.Features.HR.Payroll.Controllers;
using LS.Api.Features.Loans;
using LS.Application.Features.ControlPlane.Modules;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace LS.Tests.Integration;

public sealed class SaccoOperationAuthorizationTests
{
    [Theory]
    [InlineData("BatchesList", typeof(CheckOffController), nameof(CheckOffController.GetBatches), "checkoff.view", "checkoff.prepare")]
    [InlineData("BatchDetails", typeof(CheckOffController), nameof(CheckOffController.GetBatchDetails), "checkoff.view", "checkoff.post")]
    [InlineData("SavingsInterest", typeof(SavingsInterestController), nameof(SavingsInterestController.GetRuns), "dividends.view", "dividends.approve")]
    [InlineData("Payroll", typeof(PayrollController), nameof(PayrollController.GetDashboardStats), "hr.payroll.view", "hr.payroll.run")]
    [InlineData("AccountingDlq", typeof(FinanceController), nameof(FinanceController.GetIntegrationErrors), "accounting-integrations.view", "accounting-integrations.retry")]
    [InlineData("BalanceCheck", typeof(FinanceController), nameof(FinanceController.GetBalanceCheck), "transactions.view", "transactions.create")]
    [InlineData("FinancialYears", typeof(FinanceController), nameof(FinanceController.GetFinancialYears), "transactions.view", "financial-years.close")]
    [InlineData("GlMappings", typeof(FinanceController), nameof(FinanceController.GetLedgerAccountMappings), "gl-mappings.view", "gl-mappings.manage")]
    [InlineData("LoanGuarantees", typeof(LoanApplicationsController), nameof(LoanApplicationsController.GetGuarantorSummary), "applications.view", "applications.approve")]
    [InlineData("LoanApplications", typeof(LoanApplicationsController), nameof(LoanApplicationsController.GetApplications), "applications.view", "applications.approve")]
    public async Task Signed_in_route_and_api_require_the_same_read_grant(
        string component, Type controller, string action, string readPermission, string writePermission)
    {
        var route = typeof(SaccoOperationPolicies).Assembly.GetTypes().Single(type => type.Name == component);
        var routePolicy = route.GetCustomAttribute<AuthorizeAttribute>()!.Policy!;
        var endpointPolicy = controller.GetMethod(action)!.GetCustomAttribute<RequirePermissionAttribute>()!.Policy!;
        Assert.Equal(readPermission, routePolicy);
        Assert.Equal(PermissionAuthorizationConstants.BuildPolicyName(readPermission), endpointPolicy);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization(SaccoOperationPolicies.Configure);
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionAuthorizationPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<IEffectiveModulePolicy>(new FixedModulePolicy(["core"], (readPermission, "core"), (writePermission, "core")));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        var reader = Principal(new Claim("permission", readPermission));
        var operatorWithoutRead = Principal(new Claim("permission", writePermission));
        var administrator = Principal(new Claim(ClaimTypes.Role, "System Administrator"));

        foreach (var policy in new[] { routePolicy, endpointPolicy })
        {
            Assert.False((await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), policy)).Succeeded);
            Assert.False((await authorization.AuthorizeAsync(operatorWithoutRead, policy)).Succeeded);
            Assert.True((await authorization.AuthorizeAsync(reader, policy)).Succeeded);
            // An administrator role opens nothing by itself; its holders have the permission too.
            Assert.False((await authorization.AuthorizeAsync(administrator, policy)).Succeeded);
        }

        Assert.False((await authorization.AuthorizeAsync(reader, writePermission)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(operatorWithoutRead, writePermission)).Succeeded);
    }

    /// <summary>A page that asks for a permission nobody registered fails as soon as it is drawn.</summary>
    [Fact]
    public void Every_permission_a_page_asks_for_is_registered()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(root!.FullName, "LlanSacco.slnx")))
        {
            root = root.Parent;
        }

        var options = new AuthorizationOptions();
        SaccoOperationPolicies.Configure(options);

        // The control panel has policies of its own.
        var asked = Directory.EnumerateFiles(Path.Combine(root.FullName, "src", "Frontend", "Web", "LS.UI.Blazor"), "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "\\bPolicy\\s*=\\s*\"([a-z][^\"@]*)\""))
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("checkoff.reverse", asked);
        Assert.Empty(asked.Where(policy => options.GetPolicy(policy) is null));
    }

    private static ClaimsPrincipal Principal(Claim claim) =>
        new(new ClaimsIdentity([claim], "SaccoOperationTest"));
}
