using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.Banking.Savings.Contracts.Repositories;

public interface ISavingsTransactionRepository : IRepository<SavingsTransaction>
{
    /// <summary>What members held in a product just before <paramref name="before"/>, from their transactions.</summary>
    Task<decimal> GetProductBalanceAsync(Guid savingsProductId, DateTimeOffset before, CancellationToken cancellationToken);

    /// <summary>Every active account of a product with all its transactions, read in one statement so they agree.</summary>
    Task<IReadOnlyList<SavingsAccountMovement>> ListMovementsAsync(Guid savingsProductId, CancellationToken cancellationToken);
}
