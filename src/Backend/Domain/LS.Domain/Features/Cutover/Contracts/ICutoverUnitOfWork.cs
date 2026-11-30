using LS.Domain.Features.Cutover.Contracts.Repositories;
using LS.Domain.Shared.Contracts;

namespace LS.Domain.Features.Cutover.Contracts;

/// <summary>The Cutover context owns opening-balance batches. It never writes another context's data directly.</summary>
public interface ICutoverUnitOfWork : ITransactionalUnitOfWork
{
    IOpeningBalanceBatchRepository OpeningBalanceBatchRepository { get; }
    IOpeningBalanceRowRepository OpeningBalanceRowRepository { get; }
}
