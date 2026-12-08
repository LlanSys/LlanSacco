namespace LS.Domain.Features.Banking.Savings.Enums;

public enum SavingsTransactionType
{
    Deposit,
    Withdrawal,
    Interest,
    Fee,
    GuarantorRecovery,

    /// <summary>Opening balance loaded at cutover; carries no ledger event (the opening journal covers it).</summary>
    Opening,

    /// <summary>Tax taken from interest, owed to the tax authority.</summary>
    WithholdingTax
}
