using System.Collections.Frozen;

namespace LS.SharedKernel.Features.ControlPlane.Modules;

/// <summary>
/// The modules this deployment contains, and the module that owns each page. Database records can configure these modules
/// but cannot add pages or code. A new page must be listed here. The module catalogue seed must agree for pages that have
/// a menu.
/// </summary>
public static class DeployedModuleManifest
{
    public static IReadOnlySet<string> Modules { get; } = new[]
    {
        "core", "iam", "accounting", "membership", "banking", "loans", "checkoff", "hr", "cutover", "payments", "showcase"
    }
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The modules every workspace has from the start and cannot lose.</summary>
    public static IReadOnlySet<string> EssentialModules { get; } = new[] { "core", "iam" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Page paths without route parameters. A detail page belongs to the module of its nearest listed parent path.</summary>
    public static IReadOnlyDictionary<string, string> Pages { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["/dashboard"] = "core",
        ["/admin"] = "core",
        ["/admin/branches"] = "core",
        ["/admin/org-settings"] = "core",

        ["/admin/access-catalog"] = "iam",
        ["/admin/iam"] = "iam",
        ["/admin/menus"] = "iam",
        ["/admin/settings"] = "iam",
        ["/admin/sign-in"] = "iam",

        ["/accounting"] = "accounting",
        ["/accounting/approval-policy"] = "accounting",
        ["/accounting/balance-check"] = "accounting",
        ["/accounting/balance-sheet"] = "accounting",
        ["/accounting/chart-of-accounts"] = "accounting",
        ["/accounting/dlq"] = "accounting",
        ["/accounting/financial-years"] = "accounting",
        ["/accounting/gl-mappings"] = "accounting",
        ["/accounting/income-statement"] = "accounting",
        ["/accounting/journal-entry"] = "accounting",
        ["/accounting/journals"] = "accounting",
        ["/accounting/journals/mine"] = "accounting",
        ["/accounting/journals/pending"] = "accounting",
        ["/accounting/trial-balance"] = "accounting",

        ["/membership"] = "membership",
        ["/membership/guarantors/nominate"] = "membership",
        ["/membership/guarantors/requests"] = "membership",
        ["/membership/list"] = "membership",
        ["/membership/onboarding"] = "membership",
        ["/membership/pending-approvals"] = "membership",

        ["/banking"] = "banking",
        ["/banking/dividends"] = "banking",
        ["/banking/reversals"] = "banking",
        ["/banking/savings-interest"] = "banking",
        ["/banking/savings-products"] = "banking",
        ["/banking/settings"] = "banking",
        ["/banking/share-products"] = "banking",
        ["/banking/tellers"] = "banking",
        ["/banking/transactions"] = "banking",

        ["/loans"] = "loans",
        ["/loans/applications"] = "loans",
        ["/loans/apply"] = "loans",
        ["/loans/guarantor-reconciliation"] = "loans",
        ["/loans/my-guarantees"] = "loans",
        ["/loans/products"] = "loans",
        ["/loans/reversals"] = "loans",
        ["/loans/transactions"] = "loans",

        ["/checkoff/batches"] = "checkoff",
        ["/checkoff/employers"] = "checkoff",
        ["/checkoff/reversals"] = "checkoff",

        ["/admin/departments"] = "hr",
        ["/admin/employees"] = "hr",
        ["/hr"] = "hr",
        ["/hr/payroll"] = "hr",
        ["/hr/payroll/settings"] = "hr",

        ["/billing"] = "payments",
        ["/features/payments"] = "payments",
        ["/payments/cancel"] = "payments",
        ["/payments/success"] = "payments",

        ["/counter"] = "showcase"
    }
        .ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>The module of a page, or of the nearest listed page above it. Null for a path this deployment does not know.</summary>
    public static string? FindModule(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        for (var route = path.Split('?', '#')[0].TrimEnd('/'); route.Length > 0; route = route[..Math.Max(route.LastIndexOf('/'), 0)])
        {
            if (Pages.TryGetValue(route, out var module))
            {
                return module;
            }
        }

        return null;
    }
}
