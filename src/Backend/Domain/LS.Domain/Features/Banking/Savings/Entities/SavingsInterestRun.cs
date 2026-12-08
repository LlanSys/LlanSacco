using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Savings.Entities;

/// <summary>A year's interest for one savings product: prepared, approved by someone else, then paid to members.</summary>
public class SavingsInterestRun : BaseEntity, IRetainedFinancialRecord
{
    public Guid SavingsProductId { get; set; }

    /// <summary>The calendar year the financial year ends in.</summary>
    public int Year { get; set; }

    /// <summary>The yearly rate members approved, as a percentage.</summary>
    public decimal Rate { get; set; }

    public decimal WithholdingTaxRate { get; set; }
    public SavingsInterestRunStatus Status { get; set; }
    public int AccountCount { get; set; }
    public decimal TotalInterest { get; set; }
    public decimal TotalTax { get; set; }
    public required string PreparedBy { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }

    /// <summary>Evidence of the members' decision, for example the AGM minute number.</summary>
    public string? ApprovalReference { get; set; }

    public DateTimeOffset? PaidAt { get; set; }
}
