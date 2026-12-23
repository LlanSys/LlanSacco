namespace LS.SharedKernel.Features.Loans.Reversals;

/// <summary>Every kind of loan transaction, as people read it. Lists and filters share these names.</summary>
public static class LoanTransactionTitles
{
    /// <summary>The kinds in the order a list shows them, each with its title.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> All { get; } =
    [
        new("Disbursement", "Loan disbursement"),
        new("Repayment", "Loan repayment"),
        new("GuarantorRecovery", "Guarantor recovery")
    ];

    private static readonly Dictionary<string, string> Titles = new(All, StringComparer.Ordinal);

    public static string Of(string kind) => Titles[kind];
}
