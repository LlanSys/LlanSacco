using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.Banking.Shares.Contracts.Repositories;

public interface IShareTransactionRepository : IRepository<ShareTransaction>
{
    /// <summary>Every share account with all its transactions, read in one statement so they agree.</summary>
    Task<IReadOnlyList<ShareAccountMovement>> ListMovementsAsync(CancellationToken cancellationToken);
}
