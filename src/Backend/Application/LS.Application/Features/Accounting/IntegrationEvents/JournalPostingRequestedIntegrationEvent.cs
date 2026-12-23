using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Accounting.IntegrationEvents;

/// <summary>
/// Asks Accounting to post one balanced journal. The sending context works out the entries, so Accounting needs no
/// knowledge of its products. Posting is idempotent by <paramref name="Reference"/>.
/// </summary>
/// <param name="SourceId">The business record being posted; stable across retries.</param>
/// <param name="SourceModule">
/// The module key of the sender, which alone may reverse the journal. Null only in messages saved before it was recorded.
/// </param>
public sealed record JournalPostingRequestedIntegrationEvent(
    Guid TenantId,
    Guid SourceId,
    string Reference,
    string Description,
    IReadOnlyList<JournalPostingLine> Lines,
    string? SourceModule) : IIntegrationEvent
{
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// The reference of the sender's own posted journal that this one cancels. <see cref="Lines"/> is then empty: Accounting
    /// swaps the lines it posted, so a ledger mapping changed since cannot send the reversal to a different account.
    /// </summary>
    public string? ReversesReference { get; init; }

    /// <summary>Asks Accounting to cancel <paramref name="reference"/>, a journal the same module posted.</summary>
    public static JournalPostingRequestedIntegrationEvent Reversal(
        Guid tenantId, Guid sourceId, string reference, string description, string sourceModule, DateTimeOffset occurredAt) =>
        new(tenantId, sourceId, ReversalReference(reference), description, [], sourceModule)
        {
            ReversesReference = reference,
            OccurredAt = occurredAt
        };

    /// <summary>The reference of the journal that cancels <paramref name="reference"/>.</summary>
    public static string ReversalReference(string reference) => $"{reference}-REV";
}
