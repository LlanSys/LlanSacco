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
}
