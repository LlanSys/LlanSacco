namespace LS.Domain.Features.Loans.Reversals.Enums;

/// <summary>Every kind of money movement Loans records.</summary>
public enum LoanTransactionKind
{
    Disbursement,
    Repayment,
    GuarantorRecovery
}
