using LS.Domain.Features.Accounting.Contracts.Repositories;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Accounting.DataContext;
using Microsoft.EntityFrameworkCore;

namespace LS.Persistence.Features.Accounting.Repositories;

public class JournalRepository(AccountingDBContext context) : Repository<Journal>(context), IJournalRepository
{
    private readonly AccountingDBContext _context = context;

    public async Task<Journal?> HoldForApprovalAsync(Guid journalId, CancellationToken cancellationToken)
    {
        if (_context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Holding a journal requires an owning database transaction.");
        }

        var tenantId = _context.CurrentTenantId;
        var journal = await _context.Set<Journal>()
            .FromSql($"""SELECT * FROM accounting."Journals" WHERE "Id" = {journalId} AND "TenantId" = {tenantId} FOR UPDATE""")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (journal is null)
        {
            return null;
        }

        // Read only now: a query that started before the lock was granted would miss the approval it waited for.
        journal.Lines = await _context.Set<JournalLine>().AsNoTracking()
            .Where(line => line.JournalId == journalId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        journal.Approvals = await _context.Set<JournalApproval>().AsNoTracking()
            .Where(approval => approval.JournalId == journalId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return journal;
    }

    public async Task<bool> TryReviewAsync(
        Guid journalId,
        JournalStatus outcome,
        string reviewer,
        DateTimeOffset reviewedAt,
        string? rejectionReason,
        CancellationToken cancellationToken)
    {
        if (outcome is not (JournalStatus.Posted or JournalStatus.Rejected))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A review either posts or rejects a journal.");
        }

        // The predicate and the state change are one statement, so only one of two concurrent reviews succeeds.
        var affected = await _context.Set<Journal>()
            .Where(journal => journal.Id == journalId && journal.Status == JournalStatus.PendingApproval)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(journal => journal.Status, outcome)
                    .SetProperty(journal => journal.ReviewedBy, reviewer)
                    .SetProperty(journal => journal.ReviewedAt, reviewedAt)
                    .SetProperty(journal => journal.RejectionReason, rejectionReason)
                    .SetProperty(journal => journal.UpdatedAt, reviewedAt)
                    .SetProperty(journal => journal.UpdatedBy, reviewer)
                    .SetProperty(journal => journal.RowVersion, Guid.CreateVersion7().ToByteArray()),
                cancellationToken)
            .ConfigureAwait(false);

        return affected == 1;
    }

    public async Task<bool> TryWithdrawAsync(
        Guid journalId,
        string withdrawnBy,
        DateTimeOffset withdrawnAt,
        string reason,
        CancellationToken cancellationToken)
    {
        // One statement with the same predicate as a review, so a withdrawal and a review never both succeed.
        var affected = await _context.Set<Journal>()
            .Where(journal => journal.Id == journalId && journal.Status == JournalStatus.PendingApproval)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(journal => journal.Status, JournalStatus.Withdrawn)
                    .SetProperty(journal => journal.WithdrawnAt, withdrawnAt)
                    .SetProperty(journal => journal.WithdrawalReason, reason)
                    .SetProperty(journal => journal.UpdatedAt, withdrawnAt)
                    .SetProperty(journal => journal.UpdatedBy, withdrawnBy)
                    .SetProperty(journal => journal.RowVersion, Guid.CreateVersion7().ToByteArray()),
                cancellationToken)
            .ConfigureAwait(false);

        return affected == 1;
    }
}
