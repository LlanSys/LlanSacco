using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Dividends.Entities;

/// <summary>Part of a year's surplus moved to the statutory reserve, where it cannot be shared out.</summary>
public class ReserveTransfer : BaseEntity, IRetainedFinancialRecord
{
    /// <summary>The calendar year the financial year ends in.</summary>
    public int Year { get; set; }

    /// <summary>1 for the year's first transfer. A later one tops it up when a reopened year turns out to have earned more.</summary>
    public int Number { get; set; }

    public decimal Amount { get; set; }

    public string JournalReference => $"RES-{Id:N}";
}
