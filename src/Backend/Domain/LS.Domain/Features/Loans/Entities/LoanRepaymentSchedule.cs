using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Loans.Entities;

/// <summary>
/// One monthly instalment. The expected amounts are the plan made when the loan was paid out and never change. What the member
/// has to pay is set when the instalment is charged, because extra or late payments change the interest.
/// </summary>
public class LoanRepaymentSchedule : BaseEntity
{
    public Guid LoanApplicationId { get; set; }
    public int InstallmentNumber { get; set; }
    public DateTimeOffset DueDate { get; set; }
    public decimal PrincipalExpected { get; set; }
    public decimal InterestExpected { get; set; }
    public decimal TotalExpected => PrincipalExpected + InterestExpected;

    /// <summary>The day its interest counts as income. Empty until the instalment is charged.</summary>
    public DateOnly? ChargedOn { get; set; }

    public decimal InterestCharged { get; set; }
    public decimal PrincipalDue { get; set; }
    public decimal InterestPaid { get; set; }
    public decimal PrincipalPaid { get; set; }

    public decimal InterestUnpaid => InterestCharged - InterestPaid;
    public decimal PrincipalUnpaid => PrincipalDue - PrincipalPaid;
    public decimal Unpaid => InterestUnpaid + PrincipalUnpaid;

    /// <summary>Set when the disbursement it belongs to is reversed. A new disbursement has a new schedule.</summary>
    public DateTimeOffset? CancelledAt { get; set; }

    public LoanApplication Loan { get; set; } = null!;

    public static LoanRepaymentSchedule Create(
        Guid tenantId,
        Guid loanApplicationId,
        int installmentNumber,
        DateTimeOffset dueDate,
        decimal principalExpected,
        decimal interestExpected,
        string createdBy)
    {
        return new LoanRepaymentSchedule
        {
            TenantId = tenantId,
            LoanApplicationId = loanApplicationId,
            InstallmentNumber = installmentNumber,
            DueDate = dueDate,
            PrincipalExpected = principalExpected,
            InterestExpected = interestExpected,
            CreatedBy = createdBy
        };
    }
}
