namespace LS.Domain.Features.Banking.Deposits.Enums;

public enum DepositTransactionType
{
    Deposit,
    Withdrawal,
    InterestAccrual,
    Penalty,
    WithholdingTax,

    /// <summary>Opening balance loaded at cutover; carries no ledger event (the opening journal covers it).</summary>
    Opening,

    /// <summary>Takes back a deposit recorded in error.</summary>
    DepositReversal,

    /// <summary>Returns a withdrawal recorded in error.</summary>
    WithdrawalReversal,

    /// <summary>Returns the penalty of a reversed withdrawal.</summary>
    PenaltyReversal
}
