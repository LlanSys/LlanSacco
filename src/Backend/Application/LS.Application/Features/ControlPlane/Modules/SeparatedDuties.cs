namespace LS.Application.Features.ControlPlane.Modules;

/// <summary>
/// Permissions no role template may combine: whoever holds the first prepares what the second approves or pays out. Some
/// come with later work and are listed already, so a template cannot combine them when they arrive.
/// </summary>
public static class SeparatedDuties
{
    public static IReadOnlyList<(string Prepares, string Approves)> Pairs { get; } =
    [
        ("members.create", "members.approve"),
        ("applications.create", "applications.approve"),
        ("applications.approve", "applications.disburse"),
        ("transactions.create", "transactions.approve"),
        ("transactions.create", "transactions.approve.senior"),
        ("transactions.reverse", "transactions.approve"),
        ("transactions.reverse", "transactions.approve.senior"),
        ("transactions.create", "journal-approval-policy.manage"),
        ("transactions.reverse", "journal-approval-policy.manage"),
        ("banking-transactions.reverse", "banking-transactions.reverse.approve"),
        ("loans-transactions.reverse", "loans-transactions.reverse.approve"),
        ("checkoff.reverse", "checkoff.reverse.approve"),
        ("opening-balances.prepare", "opening-balances.approve"),
        ("checkoff.prepare", "checkoff.post"),
        ("dividends.manage", "dividends.approve"),
        ("hr.payroll.run", "hr.payroll.close"),
        ("employees.create", "hr.payroll.run"),
        ("employees.edit", "hr.payroll.run")
    ];

    /// <summary>The pairs these permissions would put in one role.</summary>
    public static IReadOnlyList<(string Prepares, string Approves)> FindConflicts(IEnumerable<string> permissionKeys)
    {
        var held = permissionKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. Pairs.Where(pair => held.Contains(pair.Prepares) && held.Contains(pair.Approves))];
    }
}
