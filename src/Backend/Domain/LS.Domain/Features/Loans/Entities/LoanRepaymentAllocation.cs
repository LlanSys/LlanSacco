using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Loans.Entities;

/// <summary>
/// The part of a repayment that paid one instalment, so a reversal can undo exactly that. Whatever a repayment has beyond its
/// allocations paid interest brought forward from an earlier system, or lowered the principal ahead of the plan.
/// </summary>
public class LoanRepaymentAllocation : BaseEntity, IRetainedFinancialRecord
{
    public Guid LoanRepaymentId { get; set; }
    public Guid LoanRepaymentScheduleId { get; set; }
    public decimal Interest { get; set; }
    public decimal Principal { get; set; }
}
