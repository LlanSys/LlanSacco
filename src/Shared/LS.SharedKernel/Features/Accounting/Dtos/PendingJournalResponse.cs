using System;
using System.Collections.Generic;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>A journal entered by staff that waits for another user to approve or reject it.</summary>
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
    IReadOnlyList<JournalLineResponse> Lines);
