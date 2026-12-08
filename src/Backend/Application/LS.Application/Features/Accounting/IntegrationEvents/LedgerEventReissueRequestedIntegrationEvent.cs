using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Accounting.IntegrationEvents;

/// <summary>
/// Asks the owning context to post a failed ledger event again from its own records. Used for events saved before their
/// context published journal requests.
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
