using LS.Domain.Shared.Entities;
using LS.Domain.Features.Loans.Enums;
using System;
using System.Collections.Generic;

namespace LS.Domain.Features.Loans.Entities;

public class LoanApplication : BaseEntity
{
    public required string ApplicationNumber { get; set; }
    public Guid MemberId { get; set; }
    public Guid LoanProductId { get; set; }
    public decimal PrincipalAmount { get; set; }
    public int TermInMonths { get; set; }
    public decimal InterestRate { get; set; }
    public InterestMethod InterestMethod { get; set; }
    public LoanStatus Status { get; set; }
    public DateTimeOffset ApplicationDate { get; set; }
    public DateTimeOffset? DisbursementDate { get; set; }
    public decimal OutstandingPrincipal { get; set; }
    public decimal OutstandingInterest { get; set; }
    public decimal PendingRecoveryPrincipal { get; set; }
    public Guid? DisbursementOperationId { get; set; }
    public string? DisbursementRequestedBy { get; set; }
    public Guid? DisbursementBranchId { get; set; }
    public Guid? DisbursementCostCenterId { get; set; }
    public Guid? DisbursementPaymentChannelGlAccountId { get; set; }

    /// <summary>
    /// Set only for a loan carried over from the legacy book at cutover: the cutoff its opening balance is stated at.
    /// Such a loan was never disbursed in this system, so it has no disbursement event; the opening journal carries it.
    /// </summary>
    public DateTimeOffset? OpeningBalanceCutoff { get; set; }
    public string? SecurityFailure { get; set; }
    public decimal ApprovedExposureLimit { get; set; }
    public decimal ApprovedEligibleDeposits { get; set; }
    public decimal ApprovedDepositMultiple { get; set; }
    public string? CreditPolicyVersion { get; set; }
    public string? CreditApprovedBy { get; set; }
    public DateTimeOffset? CreditApprovedAt { get; set; }
    public Guid? PendingSecurityReviewId { get; set; }

    /// <summary>An approved reversal that Banking has not confirmed yet. Nothing else changes the loan meanwhile.</summary>
    public Guid? PendingReversalId { get; set; }

    /// <summary>What the loan goes back to if a repayment that closed it is reversed. Empty for loans closed before it was kept.</summary>
    public LoanStatus? StatusBeforeClosing { get; set; }

    /// <summary>How many of its disbursements were reversed. The next one needs a journal reference of its own.</summary>
    public int ReversedDisbursements { get; set; }

    public LoanProduct Product { get; set; } = null!;
    public ICollection<LoanGuarantor> Guarantors { get; set; } = new List<LoanGuarantor>();
    public ICollection<LoanRepaymentSchedule> Schedules { get; set; } = new List<LoanRepaymentSchedule>();
    public ICollection<LoanRepayment> Repayments { get; set; } = new List<LoanRepayment>();

    /// <summary>Everything is repaid.</summary>
    public void Close()
    {
        StatusBeforeClosing = Status;
        Status = LoanStatus.Closed;
    }

    public static LoanApplication Create(
        Guid tenantId,
        string applicationNumber,
        Guid memberId,
        Guid loanProductId,
        decimal principalAmount,
        int termInMonths,
        decimal interestRate,
        InterestMethod interestMethod,
        string createdBy)
    {
        return new LoanApplication
        {
            TenantId = tenantId,
            ApplicationNumber = applicationNumber,
            MemberId = memberId,
            LoanProductId = loanProductId,
            PrincipalAmount = principalAmount,
            TermInMonths = termInMonths,
            InterestRate = interestRate,
            InterestMethod = interestMethod,
            Status = LoanStatus.Draft,
            ApplicationDate = DateTimeOffset.UtcNow,
            OutstandingPrincipal = principalAmount,
            OutstandingInterest = 0m,
            CreatedBy = createdBy
        };
    }
}
