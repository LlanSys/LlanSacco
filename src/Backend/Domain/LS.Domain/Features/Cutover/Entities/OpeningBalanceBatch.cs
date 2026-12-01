using LS.Domain.Features.Cutover.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Cutover.Entities;

/// <summary>
/// One opening-balance import for a tenant: the member subledger rows and the opening trial balance at a cutoff,
/// validated in a dry run and approved by a second person before anything is posted.
/// </summary>
public class OpeningBalanceBatch : BaseEntity, IRetainedFinancialRecord
{
    /// <summary>The instant the legacy book is stated at (end of the last legacy business day).</summary>
    public DateTimeOffset Cutoff { get; set; }

    public OpeningBalanceBatchStatus Status { get; set; } = OpeningBalanceBatchStatus.Staged;

    /// <summary>The product and chart mapping version the rows were prepared against.</summary>
    public required string MappingVersion { get; set; }

    public string? Description { get; set; }

    public required string PreparedBy { get; set; }

    public int RowCount { get; set; }

    public int ExceptionCount { get; set; }

    public int ControlDifferenceCount { get; set; }

    public DateTimeOffset? ValidatedAt { get; set; }

    /// <summary>SHA-256 of the cutoff, mapping version and every row, taken at the dry run and re-checked at approval.</summary>
    public string? ContentHash { get; set; }

    /// <summary>The dry-run control comparison (JSON), kept with the batch as evidence.</summary>
    public string? ControlReport { get; set; }

    public string? ApprovedBy { get; set; }

    public DateTimeOffset? ApprovedAt { get; set; }

    public string? RejectedBy { get; set; }

    public string? RejectionReason { get; set; }

    public ICollection<OpeningBalanceRow> Rows { get; set; } = new List<OpeningBalanceRow>();
}
