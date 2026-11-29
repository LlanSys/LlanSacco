using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Accounting.IntegrationEvents;

/// <summary>
/// Asks the owning context to publish a ledger event again from its own records. Used when a saved event cannot be
/// replayed as-is, for example a loan event recorded before it carried the loan product identity.
/// </summary>
public sealed record LedgerEventReissueRequestedIntegrationEvent(
    Guid TenantId,
    string EventType,
    Guid SourceEventId,
    string RequestedBy) : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.CreateVersion7();
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}
