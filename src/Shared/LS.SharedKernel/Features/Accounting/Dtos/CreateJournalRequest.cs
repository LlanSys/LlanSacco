using System;
using System.Collections.Generic;

namespace LS.SharedKernel.Features.Accounting.Dtos;

public record CreateJournalRequest
{
    public required string ReferenceNumber { get; init; }
    public required string Description { get; init; }
    public DateTimeOffset TransactionDate { get; init; } = DateTimeOffset.UtcNow;
    public List<CreateJournalEntryRequest> Entries { get; init; } = new();

    /// <summary>The rejected or withdrawn journal this one corrects, if any. A correction always has a new reference.</summary>
    public Guid? SupersedesJournalId { get; init; }
}

