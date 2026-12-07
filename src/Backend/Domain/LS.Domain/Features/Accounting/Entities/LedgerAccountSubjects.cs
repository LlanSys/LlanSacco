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

    public static IReadOnlyList<string> All { get; } = [LoanProduct, SavingsProduct, DepositProduct, ShareProduct, DefaultPaymentChannel, FeeIncome];

    public static bool IsSupported(string? subject) => subject is not null && All.Contains(subject, StringComparer.Ordinal);

    public static bool IsTenantWide(string subject) => subject is DefaultPaymentChannel or FeeIncome;

    public static AccountType ControlAccountType(string subject) => subject switch
    {
        LoanProduct => AccountType.Asset,
        SavingsProduct => AccountType.Liability,
        DepositProduct => AccountType.Liability,
        ShareProduct => AccountType.Equity,
        DefaultPaymentChannel => AccountType.Asset,
        FeeIncome => AccountType.Revenue,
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
