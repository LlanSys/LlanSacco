using System;
using System.Collections.Generic;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>A journal entered by staff that waits for other users to approve or reject it.</summary>
/// <param name="SeniorApprovalsNeeded">How many of the approvals still missing must be senior.</param>
/// <param name="ApproveProblem">Why the signed-in user cannot approve it; null when they can.</param>
public sealed record PendingJournalResponse(
    Guid Id,
    string ReferenceNumber,
    string Description,
    DateTimeOffset TransactionDate,
    decimal Amount,
    string PreparedBy,
    DateTimeOffset SubmittedAt,
    bool PreparedByYou,
    string? CorrectsReference,
    string? ReversalOfReference,
    int RequiredApprovals,
    int SeniorApprovalsNeeded,
    IReadOnlyList<JournalApprovalResponse> Approvals,
    string? ApproveProblem,
    bool CanReject,
    IReadOnlyList<JournalLineResponse> Lines);
