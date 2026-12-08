using LS.Domain.Features.Accounting.Enums;

namespace LS.Domain.Features.Accounting.Entities;

/// <summary>Posting subjects a <see cref="LedgerAccountMapping"/> may describe, with the account types each requires.</summary>
public static class LedgerAccountSubjects
{
    public const string LoanProduct = "LOAN_PRODUCT";
    public const string SavingsProduct = "SAVINGS_PRODUCT";
    public const string ShareProduct = "SHARE_PRODUCT";
    public const string DepositProduct = "DEPOSIT_PRODUCT";
    public const string DefaultPaymentChannel = "DEFAULT_PAYMENT_CHANNEL";
    public const string FeeIncome = "FEE_INCOME";
    public const string InterestPayable = "INTEREST_PAYABLE";
    public const string WithholdingTaxPayable = "WITHHOLDING_TAX_PAYABLE";
    public const string PenaltyIncome = "PENALTY_INCOME";
    public const string CashInHand = "CASH_IN_HAND";
    public const string CurrentAccounts = "CURRENT_ACCOUNTS";
    public const string CashShortages = "CASH_SHORTAGES";
    public const string CashOverages = "CASH_OVERAGES";

    private static readonly string[] TenantWide =
    [
        DefaultPaymentChannel, FeeIncome, InterestPayable, WithholdingTaxPayable, PenaltyIncome, CashInHand, CurrentAccounts,
        CashShortages, CashOverages
    ];

    public static IReadOnlyList<string> All { get; } = [LoanProduct, SavingsProduct, DepositProduct, ShareProduct, .. TenantWide];

    public static bool IsSupported(string? subject) => subject is not null && All.Contains(subject, StringComparer.Ordinal);

    public static bool IsTenantWide(string subject) => TenantWide.Contains(subject, StringComparer.Ordinal);

    public static AccountType ControlAccountType(string subject) => subject switch
    {
        LoanProduct => AccountType.Asset,
        SavingsProduct => AccountType.Liability,
        DepositProduct => AccountType.Liability,
        ShareProduct => AccountType.Equity,
        DefaultPaymentChannel => AccountType.Asset,
        FeeIncome => AccountType.Revenue,
        InterestPayable => AccountType.Liability,
        WithholdingTaxPayable => AccountType.Liability,
        PenaltyIncome => AccountType.Revenue,
        CashInHand => AccountType.Asset,
        CurrentAccounts => AccountType.Liability,
        CashShortages => AccountType.Asset,
        CashOverages => AccountType.Liability,
        _ => throw new ArgumentOutOfRangeException(nameof(subject), subject, "Unsupported ledger account subject.")
    };

    /// <summary>The interest account type, or null when the subject has no interest account.</summary>
    public static AccountType? InterestAccountType(string subject) => subject switch
    {
        LoanProduct => AccountType.Revenue,
        SavingsProduct => AccountType.Expense,
        DepositProduct => AccountType.Expense,
        _ => null
    };
}
