using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.Loans.Reversals.Contracts.Repositories;

public interface ILoanReversalRepository : IRepository<LoanReversal>
{
    /// <summary>One page of the loan transactions, newest first, with the number that match.</summary>
    Task<(IReadOnlyList<LoanTransactionRow> Rows, int Total)> ListTransactionsAsync(
        LoanTransactionFilter filter, int skip, int take, CancellationToken cancellationToken);
}
