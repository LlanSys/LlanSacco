using LS.Domain.Features.Accounting.Enums;

namespace LS.Domain.Features.Accounting.Entities;

/// <summary>
/// The posting subjects any organization needs. Features add their own (see ILedgerSubjects in the Accounting application
/// layer).
/// </summary>
public static class LedgerAccountSubjects
{
    public const string DefaultPaymentChannel = "DEFAULT_PAYMENT_CHANNEL";
    public const string FeeIncome = "FEE_INCOME";
    public const string WithholdingTaxPayable = "WITHHOLDING_TAX_PAYABLE";
    public const string RetainedEarnings = "RETAINED_EARNINGS";
    public const string PenaltyIncome = "PENALTY_INCOME";
    public const string CashInHand = "CASH_IN_HAND";
    public const string CashShortages = "CASH_SHORTAGES";
    public const string CashOverages = "CASH_OVERAGES";

    public static IReadOnlyList<LedgerAccountSubject> All { get; } =
    [
        new(DefaultPaymentChannel, "Default payment channel", AccountType.Asset, "All channels without their own account"),
        new(FeeIncome, "Fee income", AccountType.Revenue, "All fees without their own account"),
        new(WithholdingTaxPayable, "Withholding tax payable", AccountType.Liability, "All products"),
        new(RetainedEarnings, "Retained earnings", AccountType.Equity, "The whole organization"),
        new(PenaltyIncome, "Penalty income", AccountType.Revenue, "All products"),
        new(CashInHand, "Cash in hand", AccountType.Asset, "All cash"),
        new(CashShortages, "Cash shortages", AccountType.Asset, "All cash"),
        new(CashOverages, "Cash overages", AccountType.Liability, "All cash")
    ];
}
