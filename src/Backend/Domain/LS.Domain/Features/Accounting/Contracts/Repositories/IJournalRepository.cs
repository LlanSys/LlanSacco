using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.Accounting.Contracts.Repositories;

public interface IJournalRepository : IRepository<Journal>
{
    /// <summary>
    /// Records an approval (<see cref="JournalStatus.Posted"/>) or a rejection (<see cref="JournalStatus.Rejected"/>)
    /// only while the journal still awaits approval, in one database operation. False when it was reviewed
    /// or withdrawn first, so two people acting at once never both succeed.
    /// </summary>
    Task<bool> TryReviewAsync(
        Guid journalId,
        JournalStatus outcome,
        string reviewer,
        DateTimeOffset reviewedAt,
        string? rejectionReason,
        CancellationToken cancellationToken);

    /// <summary>
    /// Withdraws a journal (<see cref="JournalStatus.Withdrawn"/>) only while it still awaits approval, in one database
    /// operation. False when it was reviewed or withdrawn first.
    /// </summary>
    Task<bool> TryWithdrawAsync(
        Guid journalId,
        string withdrawnBy,
        DateTimeOffset withdrawnAt,
        string reason,
        CancellationToken cancellationToken);
}
