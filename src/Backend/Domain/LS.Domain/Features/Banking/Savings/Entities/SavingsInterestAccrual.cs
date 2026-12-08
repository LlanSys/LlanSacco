using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Savings.Entities;

/// <summary>One day's estimated interest cost for a whole savings product. The yearly run replaces the estimate.</summary>
public class SavingsInterestAccrual : BaseEntity, IRetainedFinancialRecord
{
    public Guid SavingsProductId { get; set; }
    public DateOnly AccruedOn { get; set; }

    /// <summary>What members held in the product at the end of the day.</summary>
    public decimal ClosingBalance { get; set; }

    public decimal Rate { get; set; }
    public decimal Amount { get; set; }
}
