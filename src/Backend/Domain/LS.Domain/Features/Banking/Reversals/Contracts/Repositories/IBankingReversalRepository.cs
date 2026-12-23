using LS.Domain.Features.Banking.Reversals.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.Banking.Reversals.Contracts.Repositories;

public interface IBankingReversalRepository : IRepository<BankingReversal>
{
    /// <summary>One page of the transactions in every Banking table, newest first, with the number that match.</summary>
    Task<(IReadOnlyList<BankingTransactionRow> Rows, int Total)> ListTransactionsAsync(
        BankingTransactionFilter filter, int skip, int take, CancellationToken cancellationToken);
}
