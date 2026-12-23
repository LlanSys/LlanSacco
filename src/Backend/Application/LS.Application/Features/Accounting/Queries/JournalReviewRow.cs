using LS.Domain.Features.Accounting.Enums;
using LS.SharedKernel.Features.Accounting.Dtos;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>A journal entered by staff, read once for the approval queue or its preparer's list.</summary>
internal sealed record JournalReviewRow(
    Guid Id,
    string ReferenceNumber,
    string Description,
    DateTimeOffset TransactionDate,
    JournalStatus Status,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt,
    string? RejectionReason,
    DateTimeOffset? WithdrawnAt,
    string? WithdrawalReason,
    Guid? SupersedesJournalId,
    List<JournalLineResponse> Lines)
{
    public decimal Amount => Lines.Sum(line => line.Debit);
}
