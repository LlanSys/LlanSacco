namespace LS.Domain.Features.Banking.Reversals.Enums;

/// <summary>Every kind of transaction Banking records, whichever table holds it.</summary>
public enum BankingTransactionKind
{
    SavingsDeposit,
    SavingsWithdrawal,
    SavingsFee,
    SavingsInterest,
    Dividend,
    WithholdingTax,
    GuarantorRecovery,
    OpeningBalance,
    TermDeposit,
    TermDepositWithdrawal,
    TermDepositPenalty,
    TermDepositInterest,
    SharePurchase,
    ShareTransfer,
    ShareAdjustment,
    CounterDeposit,
    CounterWithdrawal,
    BankToVault,
    VaultToBank,
    CashTransfer,
    TillVariance,

    /// <summary>A transaction that cancels another one.</summary>
    Reversal
}
