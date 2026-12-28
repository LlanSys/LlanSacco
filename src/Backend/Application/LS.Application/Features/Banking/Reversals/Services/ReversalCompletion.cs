using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Ledger;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Banking.Reversals.Services;

/// <summary>Carries out a reversal that may go ahead. The balances and the request for the offsetting journal commit together.</summary>
internal sealed class ReversalCompletion(IContextEventPublisher<IBankingUnitOfWork> publisher, ICurrentTenantProvider tenantProvider)
{
    /// <param name="sourceId">The record the journal comes from, the same when it is sent again.</param>
    /// <param name="actor">Who approved it.</param>
    public async Task CarryOutAsync(
        ReversalPlan plan, Guid sourceId, string reason, string actor, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await plan.ApplyAsync($"Reversal: {reason}", actor, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(
            JournalPostingRequestedIntegrationEvent.Reversal(
                tenantProvider.TenantId,
                sourceId,
                plan.JournalReference,
                $"Reversal of {plan.JournalReference}: {reason}",
                BankingLedgerSubjects.ModuleKey,
                now),
            cancellationToken)
            .ConfigureAwait(false);
    }
}
