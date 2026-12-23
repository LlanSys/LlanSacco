using LS.Domain.Features.Accounting.Enums;
using LS.SharedKernel.Features.Accounting.Dtos;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>A journal, read once for the approval queue, its preparer's list or the register.</summary>
internal sealed record JournalReviewRow(
    Guid Id,
    string ReferenceNumber,
    string Description,
    DateTimeOffset TransactionDate,
    JournalStatus Status,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAt,
    string? RejectionReason,
    DateTimeOffset? WithdrawnAt,
    string? WithdrawalReason,
    Guid? SupersedesJournalId,
    Guid? ReversalOfJournalId,
    JournalKind Kind,
    string? SourceModule,
    Guid? ApprovalPolicyVersionId,
    int? RequiredApprovals,
    int? RequiredSeniorApprovals,
    bool IsApprovedByStaff,
    List<JournalLineResponse> Lines)
{
    public decimal Amount => Lines.Sum(line => line.Debit);
}
