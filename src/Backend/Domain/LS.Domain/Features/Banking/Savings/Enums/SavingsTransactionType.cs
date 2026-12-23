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

    /// <summary>Tax taken from interest or a dividend, owed to the tax authority.</summary>
    WithholdingTax,

    /// <summary>The yearly dividend on the member's shares, before tax.</summary>
    Dividend,

    /// <summary>Takes back a deposit recorded in error.</summary>
    DepositReversal,

    /// <summary>Returns a withdrawal recorded in error.</summary>
    WithdrawalReversal,

    /// <summary>Returns the fee of a reversed withdrawal.</summary>
    FeeReversal,

    /// <summary>Returns savings taken from a guarantor by a reversed recovery.</summary>
    GuarantorRecoveryReversal
}
