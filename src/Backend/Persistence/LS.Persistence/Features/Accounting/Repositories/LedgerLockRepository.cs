using LS.Domain.Features.Accounting.Contracts.Repositories;
using LS.Domain.Features.Accounting.Entities;
using LS.Persistence.Common;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Accounting.DataContext;

namespace LS.Persistence.Features.Accounting.Repositories;

public sealed class LedgerLockRepository(AccountingDBContext context) : Repository<LedgerLock>(context), ILedgerLockRepository
{
    private readonly AccountingDBContext _context = context;

    private string Resource => $"ledger-lock:{_context.CurrentTenantId:D}";

    public Task<DateOnly?> GetLockedThroughAsync(CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(
            q => q.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id).Select(l => (DateOnly?)l.LockedThrough),
            cancellationToken);

    public Task HoldForPostingAsync(CancellationToken cancellationToken) =>
        TransactionLock.AcquireSharedAsync(_context, Resource, cancellationToken);

    public Task HoldForChangeAsync(CancellationToken cancellationToken) =>
        TransactionLock.AcquireAsync(_context, Resource, cancellationToken);
}
