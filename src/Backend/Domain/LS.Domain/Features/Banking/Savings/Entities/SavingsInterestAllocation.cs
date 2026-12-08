using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Savings.Entities;

/// <summary>One account's share of a <see cref="SavingsInterestRun"/>, fixed when the run is prepared.</summary>
public class SavingsInterestAllocation : BaseEntity, IRetainedFinancialRecord
{
    public Guid SavingsInterestRunId { get; set; }
    public Guid SavingsAccountId { get; set; }
    public Guid MemberId { get; set; }

    /// <summary>The average of the year's daily closing balances.</summary>
    public decimal AverageBalance { get; set; }

    /// <summary>Interest due now, before tax.</summary>
    public decimal Interest { get; set; }

    public decimal WithholdingTax { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
}
