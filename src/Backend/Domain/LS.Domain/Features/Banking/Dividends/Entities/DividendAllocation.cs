using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Dividends.Entities;

/// <summary>One member's part of a <see cref="DividendRun"/>, fixed when the run is prepared.</summary>
public class DividendAllocation : BaseEntity, IRetainedFinancialRecord
{
    public Guid DividendRunId { get; set; }
    public Guid MemberId { get; set; }

    /// <summary>The average of the year's daily closing share values.</summary>
    public decimal AverageShares { get; set; }

    /// <summary>The dividend before tax.</summary>
    public decimal Dividend { get; set; }

    public decimal WithholdingTax { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
}
