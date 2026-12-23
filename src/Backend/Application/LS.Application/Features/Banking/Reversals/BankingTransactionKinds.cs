using LS.Domain.Features.Banking.Reversals.Enums;
using LS.SharedKernel.Features.Banking.Reversals;

namespace LS.Application.Features.Banking.Reversals;

/// <summary>How people read each kind of transaction, and why some are never reversed.</summary>
internal static class BankingTransactionKinds
{
    /// <summary>What the references of payments made by checkoff start with.</summary>
    private const string CheckoffPrefix = "CHK:";

    public const string AlreadyReversed = "This transaction has already been reversed.";

    public static string Title(BankingTransactionKind kind) => BankingTransactionTitles.Of(kind.ToString());

    /// <summary>Why transactions of this kind, or with this payment reference, are never reversed here; null when they can be.</summary>
    public static string? WhyNever(BankingTransactionKind kind, string? paymentReference) => kind switch
    {
        BankingTransactionKind.SavingsFee or BankingTransactionKind.TermDepositPenalty => "It is returned when its withdrawal is reversed.",
        BankingTransactionKind.SavingsInterest or BankingTransactionKind.TermDepositInterest => "Interest is corrected by its own run.",
        BankingTransactionKind.Dividend => "Dividends are corrected by their own run.",
        BankingTransactionKind.WithholdingTax => "Tax is corrected with the interest or dividend it was taken from.",
        BankingTransactionKind.GuarantorRecovery => "It is corrected in Loans, with the recovery it belongs to.",
        BankingTransactionKind.OpeningBalance => "Opening balances cannot be reversed.",
        BankingTransactionKind.ShareTransfer => "It posts nothing to the ledger. Transfer the shares back instead.",
        BankingTransactionKind.ShareAdjustment => "It posts nothing to the ledger.",
        BankingTransactionKind.CashTransfer => "It posts nothing to the ledger. Move the cash back instead.",
        BankingTransactionKind.TillVariance => "The till's next count corrects it.",
        BankingTransactionKind.Reversal => "A reversal cannot be reversed. Record the transaction again instead.",
        _ when paymentReference?.StartsWith(CheckoffPrefix, StringComparison.Ordinal) == true =>
            "It was made by checkoff, so it is corrected there.",
        _ => null
    };
}
