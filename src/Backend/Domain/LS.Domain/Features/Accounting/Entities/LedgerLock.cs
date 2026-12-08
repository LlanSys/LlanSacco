using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Accounting.Entities;

/// <summary>One locking or reopening of a financial year. The newest record says how far the books are locked.</summary>
public class LedgerLock : BaseEntity, IRetainedFinancialRecord
{
    /// <summary>The calendar year the financial year ends in.</summary>
    public int Year { get; set; }

    public bool IsReopening { get; set; }

    /// <summary>Nothing can be posted on or before this day.</summary>
    public DateOnly LockedThrough { get; set; }

    public string? Reason { get; set; }
}
