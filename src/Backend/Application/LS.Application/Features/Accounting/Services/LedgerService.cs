using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;

namespace LS.Application.Features.Accounting.Services;

public class LedgerService(
    IAccountingUnitOfWork uow,
    ICurrentTenantProvider tenantProvider,
    IBranchDirectory branches) : ILedgerService
{
    public Task<AppResponse<Guid>> PostJournalAsync(
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        IEnumerable<CreateJournalEntryRequest> entries,
        string createdBy,
        CancellationToken cancellationToken = default)
        => SaveJournalAsync(
            referenceNumber, description, transactionDate, entries, createdBy, JournalStatus.Posted, null, cancellationToken);

    public Task<AppResponse<Guid>> SubmitJournalAsync(
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        IEnumerable<CreateJournalEntryRequest> entries,
        string createdBy,
        Guid? supersedesJournalId = null,
        CancellationToken cancellationToken = default)
        => SaveJournalAsync(
            referenceNumber,
            description,
            transactionDate,
            entries,
            createdBy,
            JournalStatus.PendingApproval,
            supersedesJournalId,
            cancellationToken);

    /// <summary>The message given when a journal is dated on or before the last locked day.</summary>
    public static AppResponse<T> BooksLocked<T>(DateOnly lockedThrough)
        => AppResponses.Failure<T>(AppError.BusinessRule(
            $"The books are locked up to {lockedThrough:d MMMM yyyy}. Use a later date, or reopen the financial year."));

    /// <summary>
    /// Refuses journal lines whose branch is unknown in this workspace or deactivated. Lines without a branch are allowed.
    /// Used when a journal is submitted or posted, and again when a pending journal is approved.
    /// </summary>
    public static async Task<AppError?> CheckBranchesAsync(
        IBranchDirectory branchDirectory, IEnumerable<Guid?> branchIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(branchDirectory);
        ArgumentNullException.ThrowIfNull(branchIds);

        var ids = branchIds.OfType<Guid>().Distinct().ToArray();

        if (ids.Length == 0)
        {
            return null;
        }

        var unusable = await branchDirectory.FindUnusableAsync(ids, cancellationToken).ConfigureAwait(false);
        return unusable.Count == 0
            ? null
            : AppError.BusinessRule("A journal line uses a branch that does not exist or has been deactivated. Choose an active branch.");
    }

    private async Task<AppResponse<Guid>> SaveJournalAsync(
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        IEnumerable<CreateJournalEntryRequest> entries,
        string createdBy,
        JournalStatus status,
        Guid? supersedesJournalId,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required to post a journal."));
        }

        ArgumentNullException.ThrowIfNull(entries);

        if (string.IsNullOrWhiteSpace(referenceNumber) || referenceNumber.Length > 100)
        {
            return Invalid(nameof(CreateJournalRequest.ReferenceNumber), "Provide a journal reference of at most 100 characters.");
        }

        if (string.IsNullOrWhiteSpace(description) || description.Length > 500)
        {
            return Invalid(nameof(CreateJournalRequest.Description), "Provide a journal description of at most 500 characters.");
        }

        var lines = entries.ToList();
        var existing = await uow.JournalRepository.FirstOrDefaultAsync(
            q => q
                .Where(j => j.TenantId == tenantId && j.ReferenceNumber == referenceNumber)
                .Select(j => new Journal
                {
                    Id = j.Id,
                    CreatedBy = j.CreatedBy,
                    ReferenceNumber = j.ReferenceNumber,
                    Description = j.Description,
                    Status = j.Status,
                    TransactionDate = j.TransactionDate,
                    Lines = j.Lines.ToList()
                }),
            cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            if (existing.Status is JournalStatus.Rejected or JournalStatus.Withdrawn)
            {
                return AppResponses.Conflict<Guid>(
                    "A rejected or withdrawn journal has this reference. Enter the corrected journal under a new reference.");
            }

            var expected = lines.Select(e => (e.AccountId, e.BranchId, e.CostCenterId, e.Debit, e.Credit)).Order().ToArray();
            var actual = existing.Lines.Select(e => (e.AccountId, e.BranchId, e.CostCenterId, e.Debit, e.Credit)).Order().ToArray();

            // A repeat of the same entry returns the journal already there, posted or still awaiting approval.
            if (!(existing.Status == status || (status == JournalStatus.PendingApproval && existing.Status == JournalStatus.Posted))
                || existing.TransactionDate.UtcTicks / TimeSpan.TicksPerMicrosecond != transactionDate.UtcTicks / TimeSpan.TicksPerMicrosecond
                || !actual.SequenceEqual(expected))
            {
                return AppResponses.Conflict<Guid>("The journal reference is already associated with different posting details.");
            }

            return AppResponses.Success(existing.Id);
        }

        if (lines.Any(line => line.Debit < 0 || line.Credit < 0))
        {
            return Invalid(nameof(CreateJournalRequest.Entries), "Debit and credit values cannot be negative.");
        }

        if (lines.Any(line => line.Debit > 0 && line.Credit > 0))
        {
            return Invalid(nameof(CreateJournalRequest.Entries), "A journal line cannot have both a debit and a credit.");
        }

        if (lines.Any(line => line.Description?.Length > 500))
        {
            return Invalid(nameof(CreateJournalRequest.Entries), "Journal line descriptions must have at most 500 characters.");
        }

        var totalDebit = lines.Sum(line => line.Debit);

        if (totalDebit != lines.Sum(line => line.Credit))
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("Journal debits and credits must balance."));
        }

        if (totalDebit <= 0)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("A journal must have a positive non-zero value."));
        }

        var accountIds = lines.Select(line => line.AccountId).Distinct().ToArray();
        var accountsFound = await uow.AccountRepository.CountAsync(
            account => account.TenantId == tenantId && accountIds.Contains(account.Id), cancellationToken)
            .ConfigureAwait(false);

        if (accountsFound != accountIds.Length)
        {
            return AppResponses.NotFound<Guid>("One or more journal accounts could not be found.");
        }

        var branchRefusal = await CheckBranchesAsync(branches, lines.Select(line => line.BranchId), cancellationToken)
            .ConfigureAwait(false);

        if (branchRefusal is not null)
        {
            return AppResponses.Failure<Guid>(branchRefusal);
        }

        var journal = Journal.Create(tenantId, referenceNumber, description, transactionDate, createdBy);
        journal.SupersedesJournalId = supersedesJournalId;

        foreach (var entry in lines)
        {
            journal.Lines.Add(JournalLine.Create(
                tenantId,
                journal.Id,
                entry.AccountId,
                entry.Description,
                entry.Debit,
                entry.Credit,
                createdBy,
                entry.BranchId,
                entry.CostCenterId));
        }

        journal.Status = status;
        return await uow.ExecuteInTransactionAsync(() => SaveAsync(journal, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    private async Task<AppResponse<Guid>> SaveAsync(Journal journal, CancellationToken cancellationToken)
    {
        if (journal.SupersedesJournalId is { } supersededId)
        {
            var superseded = await uow.JournalRepository.FirstOrDefaultAsync(
                q => q.Where(j => j.Id == supersededId).Select(j => (JournalStatus?)j.Status),
                cancellationToken)
                .ConfigureAwait(false);

            if (superseded is null)
            {
                return AppResponses.NotFound<Guid>("The journal being corrected could not be found.");
            }

            if (superseded is not (JournalStatus.Rejected or JournalStatus.Withdrawn))
            {
                return AppResponses.Conflict<Guid>("Only a rejected or withdrawn journal can be corrected.");
            }

            if (await uow.JournalRepository.AnyAsync(j => j.SupersedesJournalId == supersededId, cancellationToken).ConfigureAwait(false))
            {
                return AppResponses.Conflict<Guid>("The journal has already been corrected.");
            }
        }

        // Held until the journal is saved, so a year cannot be locked between this check and the save.
        await uow.LedgerLockRepository.HoldForPostingAsync(cancellationToken).ConfigureAwait(false);
        var lockedThrough = await uow.LedgerLockRepository.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false);

        if (lockedThrough is { } day && KenyaTime.DateOf(journal.TransactionDate) <= day)
        {
            return BooksLocked<Guid>(day);
        }

        await uow.JournalRepository.CreateAsync(journal, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(journal.Id);
    }

    private static AppResponse<Guid> Invalid(string field, string message)
        => AppResponses.Failure<Guid>(AppError.Validation(new Dictionary<string, string[]> { [field] = [message] }));
}
