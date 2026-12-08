namespace LS.Domain.Features.Banking.Deposits.Enums;

public enum DepositTransactionType
{
    Deposit,
    Withdrawal,
    InterestAccrual,
    Penalty,
    WithholdingTax,

    /// <summary>Opening balance loaded at cutover; carries no ledger event (the opening journal covers it).</summary>
    Opening
}
