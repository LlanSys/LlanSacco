using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Accounting.Services;

public sealed class LedgerLocks(
    IAccountingUnitOfWork unitOfWork,
    IFinancialCalendar calendar,
    IEnumerable<ILedgerLockCheck> checks,
    TimeProvider clock) : ILedgerLocks
{
    public Task<DateOnly?> GetLockedThroughAsync(CancellationToken cancellationToken) =>
        unitOfWork.LedgerLockRepository.GetLockedThroughAsync(cancellationToken);

    /// <summary>The finished years that can be locked now, oldest first. Locking one also locks every year before it.</summary>
    public async Task<IReadOnlyList<FinancialYear>> GetOpenYearsAsync(CancellationToken cancellationToken)
    {
        var month = await calendar.GetYearEndMonthAsync(cancellationToken).ConfigureAwait(false);
        var lastFinished = FinancialYear.Containing(KenyaTime.DateOf(clock.GetUtcNow()), month).Year - 1;
        var lockedThrough = await GetLockedThroughAsync(cancellationToken).ConfigureAwait(false);

        // Before anything is locked, the last two years are enough to choose from.
        var first = lockedThrough is { } day ? FinancialYear.Containing(day.AddDays(1), month).Year : lastFinished - 1;
        return [.. Enumerable.Range(first, Math.Max(0, lastFinished - first + 1)).Select(year => new FinancialYear(year, month))];
    }

    /// <summary>The only year that can be reopened, or null when nothing is locked.</summary>
    public async Task<FinancialYear?> GetNewestLockedYearAsync(CancellationToken cancellationToken) =>
        await GetLockedThroughAsync(cancellationToken).ConfigureAwait(false) is { } day
            ? FinancialYear.Containing(day, await calendar.GetYearEndMonthAsync(cancellationToken).ConfigureAwait(false))
            : null;

    public async Task<IReadOnlyList<LedgerLockProblem>> FindProblemsAsync(FinancialYear year, CancellationToken cancellationToken)
    {
        var problems = new List<LedgerLockProblem>();
        var failed = await unitOfWork.AccountingIntegrationErrorRepository
            .CountAsync(error => error.Status != AccountingIntegrationStatuses.Resolved, cancellationToken)
            .ConfigureAwait(false);

        if (failed > 0)
        {
            problems.Add(new($"Transactions that failed to reach the ledger: {failed}.", Blocks: true));
        }

        // Once locked they could never be approved, so they are approved, rejected or withdrawn first.
        var yearEnd = KenyaTime.EndOf(year.End);
        var awaiting = await unitOfWork.JournalRepository
            .CountAsync(
                journal => journal.Status == JournalStatus.PendingApproval && journal.TransactionDate <= yearEnd,
                cancellationToken)
            .ConfigureAwait(false);

        if (awaiting > 0)
        {
            problems.Add(new($"Journals awaiting approval in this year or before it: {awaiting}.", Blocks: true));
        }

        foreach (var check in checks)
        {
            problems.AddRange(await check.FindProblemsAsync(year, cancellationToken).ConfigureAwait(false));
        }

        return problems;
    }
}
