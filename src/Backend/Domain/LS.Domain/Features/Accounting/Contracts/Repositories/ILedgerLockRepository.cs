using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.Accounting.Contracts.Repositories;

public interface ILedgerLockRepository : IRepository<LedgerLock>
{
    /// <summary>The last locked day, or null when nothing has ever been locked.</summary>
    Task<DateOnly?> GetLockedThroughAsync(CancellationToken cancellationToken);

    /// <summary>Keeps the lock from changing until the current transaction ends. Postings do not hold up each other.</summary>
    Task HoldForPostingAsync(CancellationToken cancellationToken);

    /// <summary>Waits for postings under way, then keeps others out until the current transaction ends.</summary>
    Task HoldForChangeAsync(CancellationToken cancellationToken);
}
