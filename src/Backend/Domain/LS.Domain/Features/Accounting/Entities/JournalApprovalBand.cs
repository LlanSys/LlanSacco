using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Accounting.Entities;

/// <summary>What a journal needs when its total is above the band below and at most <see cref="UpTo"/>.</summary>
public class JournalApprovalBand : BaseEntity, IRetainedFinancialRecord
{
    public Guid PolicyVersionId { get; set; }

    /// <summary>The largest total in the band; null for the top band, which has no limit.</summary>
    public decimal? UpTo { get; set; }

    public int RequiredApprovals { get; set; }

    /// <summary>How many of <see cref="RequiredApprovals"/> must come from senior approvers.</summary>
    public int RequiredSeniorApprovals { get; set; }
}
