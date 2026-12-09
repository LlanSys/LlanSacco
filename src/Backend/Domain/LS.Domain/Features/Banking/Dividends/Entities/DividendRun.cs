using LS.Domain.Features.Banking.Dividends.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Dividends.Entities;

/// <summary>A year's dividend on members' shares: prepared, approved by someone else, then paid into their savings.</summary>
public class DividendRun : BaseEntity, IRetainedFinancialRecord
{
    /// <summary>The calendar year the financial year ends in.</summary>
    public int Year { get; set; }

    /// <summary>The yearly rate members approved, as a percentage.</summary>
    public decimal Rate { get; set; }

    public decimal WithholdingTaxRate { get; set; }

    /// <summary>The savings product the dividend is paid into.</summary>
    public Guid SavingsProductId { get; set; }

    public DividendRunStatus Status { get; set; }
    public int MemberCount { get; set; }
    public decimal TotalDividend { get; set; }
    public decimal TotalTax { get; set; }
    public required string PreparedBy { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }

    /// <summary>Evidence of the members' decision, for example the AGM minute number.</summary>
    public string? ApprovalReference { get; set; }

    public DateTimeOffset? PaidAt { get; set; }
}
