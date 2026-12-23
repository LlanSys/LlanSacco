using System;
using System.Collections.Generic;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>A journal the signed-in user entered, with where it stands in approval.</summary>
/// <param name="SeniorApprovalsNeeded">How many of the approvals still missing must be senior.</param>
/// <param name="Approvals">Kept when the journal is rejected or withdrawn afterwards.</param>
public sealed record SubmittedJournalResponse(
    Guid Id,
    string ReferenceNumber,
    string Description,
    DateTimeOffset TransactionDate,
    decimal Amount,
    string Status,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? RejectionReason,
    DateTimeOffset? WithdrawnAt,
    string? WithdrawalReason,
    string? CorrectsReference,
    string? CorrectedByReference,
    string? ReversalOfReference,
    int RequiredApprovals,
    int SeniorApprovalsNeeded,
    IReadOnlyList<JournalApprovalResponse> Approvals,
    IReadOnlyList<JournalLineResponse> Lines);
