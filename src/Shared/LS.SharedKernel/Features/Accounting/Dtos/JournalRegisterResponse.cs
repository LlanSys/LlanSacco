using System;
using System.Collections.Generic;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>A posted journal with where it came from and what it is linked to.</summary>
/// <param name="Kind">A <see cref="JournalRegisterKind"/> name.</param>
/// <param name="PostedByArea">The area whose transaction posted it, such as Banking; null when staff entered it or it is unknown.</param>
/// <param name="ApprovedBy">Everyone who approved it, first to last; null for journals the system posted.</param>
/// <param name="ApprovedAt">When the last approval posted it.</param>
/// <param name="ReversedByReference">The reversal that is pending or posted, if any.</param>
/// <param name="ReversalStatus">Whether that reversal is awaiting approval or posted.</param>
/// <param name="SuggestedReversalReference">A reference to offer when it can be reversed; null when it cannot.</param>
public sealed record JournalRegisterResponse(
    Guid Id,
    string ReferenceNumber,
    string Description,
    DateTimeOffset TransactionDate,
    decimal Amount,
    string Kind,
    string? PostedByArea,
    string PreparedBy,
    DateTimeOffset PreparedAt,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    string? CorrectsReference,
    string? ReversalOfReference,
    string? ReversedByReference,
    string? ReversalStatus,
    string? SuggestedReversalReference,
    IReadOnlyList<JournalLineResponse> Lines);
