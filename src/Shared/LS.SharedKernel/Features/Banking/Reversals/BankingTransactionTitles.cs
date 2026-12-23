namespace LS.SharedKernel.Features.Banking.Reversals;

/// <summary>Every kind of Banking transaction, as people read it. Lists and filters share these names.</summary>
public static class BankingTransactionTitles
{
    /// <summary>The kinds in the order a list shows them, each with its title.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> All { get; } =
    [
        new("SavingsDeposit", "Savings deposit"),
        new("SavingsWithdrawal", "Savings withdrawal"),
        new("SavingsFee", "Withdrawal fee"),
        new("SavingsInterest", "Savings interest"),
        new("Dividend", "Dividend"),
        new("WithholdingTax", "Withholding tax"),
        new("GuarantorRecovery", "Guarantor recovery"),
        new("OpeningBalance", "Opening balance"),
        new("TermDeposit", "Fixed or recurring deposit"),
        new("TermDepositWithdrawal", "Fixed or recurring deposit withdrawal"),
        new("TermDepositPenalty", "Early withdrawal penalty"),
        new("TermDepositInterest", "Deposit interest"),
        new("SharePurchase", "Share purchase"),
        new("ShareTransfer", "Share transfer"),
        new("ShareAdjustment", "Share adjustment"),
        new("CounterDeposit", "Counter cash deposit"),
        new("CounterWithdrawal", "Counter cash withdrawal"),
        new("BankToVault", "Cash from the bank"),
        new("VaultToBank", "Cash to the bank"),
        new("CashTransfer", "Cash between vault and till"),
        new("TillVariance", "Till variance"),
        new("Reversal", "Reversal")
    ];

    private static readonly Dictionary<string, string> Titles = new(All, StringComparer.Ordinal);

    public static string Of(string kind) => Titles[kind];
}
