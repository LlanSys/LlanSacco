namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>
/// A context that can rebuild a failed ledger event from its own records when Accounting publishes
/// <see cref="IntegrationEvents.LedgerEventReissueRequestedIntegrationEvent"/>.
/// </summary>
public interface ILedgerEventReissuer
{
    bool CanReissue(string eventType);
}
