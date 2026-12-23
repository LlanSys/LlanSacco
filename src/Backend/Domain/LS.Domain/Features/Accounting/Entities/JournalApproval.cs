using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Accounting.Entities;

/// <summary>
/// One person's approval of a journal entered by staff. It is kept even when the journal is rejected or withdrawn
/// afterwards. System postings have none.
/// </summary>
public class JournalApproval : BaseEntity, IRetainedFinancialRecord
{
    public Guid JournalId { get; set; }

    public required string ApproverId { get; set; }

    /// <summary>Whether the approver was senior for this journal when they approved it.</summary>
    public bool CountedAsSenior { get; set; }

    public DateTimeOffset ApprovedAt { get; set; }
}
