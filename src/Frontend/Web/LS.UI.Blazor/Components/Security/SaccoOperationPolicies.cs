using LS.SharedKernel.Features.IAM.Menus;
using LS.SharedKernel.Features.IAM.Users;
using Microsoft.AspNetCore.Authorization;

namespace LS.UI.Blazor.Components.Security;

public static class SaccoOperationPolicies
{
    public static void Configure(AuthorizationOptions options)
    {
        string[] permissions =
        [
            "accounting-integrations.view", "accounting-integrations.retry",
            "gl-mappings.view", "gl-mappings.manage",
            "transactions.view", "transactions.create", "financial-years.close",
            "members.approve",
            "checkoff.view", "checkoff.prepare", "checkoff.post",
            "opening-balances.view", "opening-balances.prepare", "opening-balances.approve",
            "hr.payroll.view", "hr.payroll.run", "hr.payroll.close", "hr.payroll.settings",
            "applications.create", "applications.view", "applications.approve", "applications.disburse",
            "products.view", "products.manage", "banking-products.view", "banking-products.manage", "banking-accounts.view",
            "banking-accounts.open", "banking-transactions.post", "teller-tills.manage", "vault-transfers.create",
            "dividends.view", "dividends.manage", "dividends.approve",
            "sign_in.view"
        ];

        foreach (var permission in permissions)
        {
            options.AddPolicy(
                permission,
                policy => policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(context => RoleAccessRules.HasFullWorkspaceAccess(context.User)
                        || context.User.Claims.Any(claim =>
                            string.Equals(claim.Type, "permission", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(claim.Value, permission, StringComparison.OrdinalIgnoreCase))));
        }

        foreach (var route in PageAccess.Routes)
        {
            options.AddPolicy(
                PageAccess.Policy(route),
                policy => policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(context => RoleAccessRules.HasFullWorkspaceAccess(context.User)
                        || PageAccess.CanOpen(route, context.User.Claims
                            .Where(static claim => string.Equals(claim.Type, "permission", StringComparison.OrdinalIgnoreCase))
                            .Select(static claim => claim.Value))));
        }
    }
}
