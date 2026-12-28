using System.Collections.Frozen;

namespace LS.SharedKernel.Features.IAM.Menus;

/// <summary>
/// The permissions each shipped page needs to load its data. Menus and pages both use it, so a menu never leads to a page
/// that refuses the user, and a section appears when the user can open at least one page in it. It is a floor: a
/// permission set on a menu entry applies as well.
/// </summary>
/// <remarks>
/// Pages every signed-in user may open (the dashboard, the profile and member self-service) are not listed. Platform
/// pages follow <c>PlatformAccess</c> instead.
/// </remarks>
public static class PageAccess
{
    /// <summary>Each page with its alternatives: the user needs every permission of at least one of them.</summary>
    private static readonly FrozenDictionary<string, string[][]> Pages = new Dictionary<string, string[][]>(StringComparer.OrdinalIgnoreCase)
    {
        ["/accounting/approval-policy"] = [["journal-approval-policy.manage"]],
        ["/accounting/balance-check"] = [["transactions.view"]],
        ["/accounting/balance-sheet"] = [["transactions.view"]],
        ["/accounting/chart-of-accounts"] = [["transactions.view"]],
        ["/accounting/dlq"] = [["accounting-integrations.view"]],
        ["/accounting/financial-years"] = [["transactions.view"]],
        ["/accounting/gl-mappings"] = [["gl-mappings.view"]],
        ["/accounting/income-statement"] = [["transactions.view"]],
        // The entry form lists the ledger accounts, so creating a journal also needs read access to them.
        ["/accounting/journal-entry"] = [["transactions.create", "transactions.view"]],
        ["/accounting/journals"] = [["transactions.view"]],
        // Whoever enters journals or reverses them follows what they submitted.
        ["/accounting/journals/mine"] = [["transactions.create"], ["transactions.reverse"]],
        ["/accounting/journals/pending"] = [["transactions.approve"], ["transactions.approve.senior"]],
        ["/accounting/trial-balance"] = [["transactions.view"]],

        ["/admin/access-catalog"] = [["menus.view"]],
        ["/admin/branches"] = [["branches.view"]],
        ["/admin/departments"] = [["departments.view"]],
        ["/admin/employees"] = [["employees.view"]],
        ["/admin/iam"] = [["roles.view"], ["roles.manage_permissions"], ["users.view"]],
        ["/admin/menus"] = [["menus.view"]],
        ["/admin/org-settings"] = [["tenant-settings.view"]],
        ["/admin/settings"] = [["menus.view"]],
        ["/admin/sign-in"] = [["sign_in.view"]],
        ["/features/payments"] = [["payments.view"]],

        ["/banking/dividends"] = [["dividends.view"]],
        // Whoever asks for reversals follows their own requests.
        ["/banking/reversals"] = [["banking-transactions.reverse"], ["banking-transactions.reverse.approve"]],
        ["/banking/savings-interest"] = [["dividends.view"]],
        ["/banking/savings-products"] = [["banking-products.view"]],
        ["/banking/settings"] = [["dividends.view"]],
        ["/banking/share-products"] = [["banking-products.view"]],
        ["/banking/tellers"] = [["banking-accounts.view"]],
        ["/banking/transactions"] = [["banking-accounts.view"]],

        ["/checkoff/batches"] = [["checkoff.view"]],
        ["/checkoff/employers"] = [["checkoff.view"]],
        ["/checkoff/reversals"] = [["checkoff.reverse"], ["checkoff.reverse.approve"]],
        ["/hr/payroll"] = [["hr.payroll.view"]],
        ["/hr/payroll/settings"] = [["hr.payroll.settings"]],

        ["/loans/applications"] = [["applications.view"]],
        // The form lists the loan products.
        ["/loans/apply"] = [["applications.create", "products.view"]],
        ["/loans/guarantor-reconciliation"] = [["applications.view", "banking-accounts.view"]],
        ["/loans/products"] = [["products.view"]],
        // Whoever asks for reversals follows their own requests.
        ["/loans/reversals"] = [["loans-transactions.reverse"], ["loans-transactions.reverse.approve"]],
        ["/loans/transactions"] = [["applications.view"]],

        ["/membership/list"] = [["members.view"]],
        ["/membership/members/{Id:guid}"] = [["members.view"]],
        ["/membership/onboarding"] = [["members.create"]],
        ["/membership/pending-approvals"] = [["members.approve"]],
    }
        .ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Section pages with the paths of the pages they lead to.</summary>
    private static readonly FrozenDictionary<string, string[]> Sections = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["/accounting"] = ["/accounting/"],
        ["/admin"] = ["/admin/", "/features/payments"],
        ["/banking"] = ["/banking/"],
        ["/hr"] = ["/hr/"],
        ["/loans"] = ["/loans/"],
        ["/membership"] = ["/membership/"],
    }
        .ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every page and section this class has a rule for.</summary>
    public static IReadOnlyCollection<string> Routes { get; } = [.. Pages.Keys.Concat(Sections.Keys).Order(StringComparer.Ordinal)];

    /// <summary>The authorization policy of a listed page. An unlisted path is a mistake, so it throws.</summary>
    public static string Policy(string route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return Pages.ContainsKey(route) || Sections.ContainsKey(route)
            ? $"page:{route}"
            : throw new ArgumentException($"'{route}' has no page access rule.", nameof(route));
    }

    /// <summary>True when the permissions open the page. A path without a rule, such as a custom menu link, is open.</summary>
    public static bool CanOpen(string path, IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(permissions);
        var held = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var route = path.Split('?', '#')[0].TrimEnd('/');

        return Alternatives(route) is not { } alternatives || alternatives.Any(needed => needed.All(held.Contains));
    }

    /// <summary>The alternatives that open a listed page or section, or null when the path has no rule.</summary>
    public static IReadOnlyList<IReadOnlyList<string>>? Alternatives(string route)
    {
        ArgumentNullException.ThrowIfNull(route);

        if (Pages.TryGetValue(route, out var page))
        {
            return page;
        }

        return Sections.TryGetValue(route, out var children)
            ? [.. Pages
                .Where(entry => children.Any(child => entry.Key.StartsWith(child, StringComparison.OrdinalIgnoreCase)))
                .SelectMany(static entry => entry.Value)]
            : null;
    }
}
