using LS.Domain.Features.Banking.Reversals.Enums;

namespace LS.Application.Features.Banking.Reversals.Contracts.Interfaces;

/// <summary>Knows how one group of Banking transactions is taken back.</summary>
internal interface ITransactionReverser
{
    bool Reverses(BankingTransactionKind kind);

    /// <summary>The plan for a transaction, or null when there is no such transaction.</summary>
    Task<ReversalPlan?> PlanAsync(ReversalStep step, CancellationToken cancellationToken);
}
