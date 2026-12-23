using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;
using LS.Domain.Features.Accounting.Enums;
using System;
using System.Collections.Generic;

namespace LS.Domain.Features.Accounting.Entities;

public class Journal : BaseEntity, IRetainedFinancialRecord
{
    public required string ReferenceNumber { get; set; }
    public required string Description { get; set; }
    public JournalStatus Status { get; set; }
    public DateTimeOffset TransactionDate { get; set; }

    /// <summary>Operational unless the journal opens, corrects or closes a book.</summary>
    public JournalKind Kind { get; set; } = JournalKind.Operational;

    /// <summary>The cutover batch that produced an opening journal; null for every other journal.</summary>
    public Guid? SourceBatchId { get; set; }

    /// <summary>
    /// Who gave the final approval or rejected a journal entered by staff; null for system postings and pending journals.
    /// <see cref="Approvals"/> has everyone who approved it.
    /// </summary>
    public string? ReviewedBy { get; set; }

    public DateTimeOffset? ReviewedAt { get; set; }

    /// <summary>Why the reviewer rejected the journal; null unless it was rejected.</summary>
    public string? RejectionReason { get; set; }

    /// <summary>When the preparer (<c>CreatedBy</c>, the only person who may) recalled the journal; null unless it was withdrawn.</summary>
    public DateTimeOffset? WithdrawnAt { get; set; }

    /// <summary>Why the preparer recalled the journal; null unless it was withdrawn.</summary>
    public string? WithdrawalReason { get; set; }

    /// <summary>The rejected or withdrawn journal this one corrects; null for every other journal.</summary>
    public Guid? SupersedesJournalId { get; set; }

    /// <summary>
    /// The posted journal this one cancels, with every debit and credit swapped; null for every other journal. The original
    /// stays posted. It has at most one reversal that is pending or posted.
    /// </summary>
    public Guid? ReversalOfJournalId { get; set; }

    /// <summary>The module whose transaction posted this journal, such as "banking"; null when staff entered it or it is unknown.</summary>
    public string? SourceModule { get; set; }

    /// <summary>The approval policy it was submitted under; null for system postings and for journals older than the policy.</summary>
    public Guid? ApprovalPolicyVersionId { get; set; }

    /// <summary>How many people must approve it, fixed when it was submitted; null for system postings.</summary>
    public int? RequiredApprovals { get; set; }

    /// <summary>How many of them must be senior, fixed when it was submitted; null for system postings.</summary>
    public int? RequiredSeniorApprovals { get; set; }

    public ICollection<JournalLine> Lines { get; set; } = new List<JournalLine>();

    public ICollection<JournalApproval> Approvals { get; set; } = [];

    public static Journal Create(
        Guid tenantId,
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        string createdBy)
    {
        return new Journal
        {
            TenantId = tenantId,
            ReferenceNumber = referenceNumber,
            Description = description,
            Status = JournalStatus.Draft,
            TransactionDate = transactionDate,
            CreatedBy = createdBy
        };
    }
}
