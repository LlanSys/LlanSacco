using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using System.Globalization;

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
        string? sourceModule = null,
        CancellationToken cancellationToken = default)
        => SaveJournalAsync(
            referenceNumber,
            description,
            transactionDate,
            entries,
            createdBy,
            new Purpose(JournalStatus.Posted, SourceModule: sourceModule),
            cancellationToken);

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
            new Purpose(JournalStatus.PendingApproval, SupersedesJournalId: supersedesJournalId),
            cancellationToken);

    public async Task<AppResponse<Guid>> SubmitReversalAsync(
        Guid journalId,
        string referenceNumber,
        DateTimeOffset transactionDate,
        string reason,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        var original = await uow.JournalRepository.FirstOrDefaultAsync(
            q => q
                .Where(j => j.Id == journalId)
                .Select(j => new Journal
                {
                    Id = j.Id,
                    ReferenceNumber = j.ReferenceNumber,
                    Description = j.Description,
                    Status = j.Status,
                    Kind = j.Kind,
                    TransactionDate = j.TransactionDate,
                    Approvals = j.Approvals.ToList(),
                    ReversalOfJournalId = j.ReversalOfJournalId,
                    SourceModule = j.SourceModule,
                    CreatedBy = j.CreatedBy,
                    Lines = j.Lines.ToList()
                }),
            cancellationToken)
            .ConfigureAwait(false);

        if (original is null)
        {
            return AppResponses.NotFound<Guid>("Journal not found.");
        }

        if (FindReversalProblem(original) is { } problem)
        {
            return AppResponses.Failure<Guid>(problem);
        }

        if (KenyaTime.DateOf(transactionDate) < KenyaTime.DateOf(original.TransactionDate))
        {
            return Invalid(
                nameof(ReverseJournalRequest.TransactionDate),
                $"A reversal cannot be dated before the journal it reverses ({KenyaTime.DateOf(original.TransactionDate).ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}).");
        }

        return await SaveJournalAsync(
            referenceNumber,
            $"Reversal of {original.ReferenceNumber}: {reason}",
            transactionDate,
            Swap(original.Lines),
            createdBy,
            new Purpose(JournalStatus.PendingApproval, ReversalOfJournalId: original.Id),
            cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AppResponse<Guid>> PostReversalAsync(
        string originalReference,
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        string createdBy,
        string sourceModule,
        CancellationToken cancellationToken = default)
    {
        var module = ModuleKeys.Normalize(sourceModule);
        var original = await uow.JournalRepository.FirstOrDefaultAsync(
            q => q
                .Where(j => j.ReferenceNumber == originalReference)
                .Select(j => new Journal
                {
                    Id = j.Id,
                    ReferenceNumber = j.ReferenceNumber,
                    Description = j.Description,
                    Status = j.Status,
                    ReversalOfJournalId = j.ReversalOfJournalId,
                    SourceModule = j.SourceModule,
                    CreatedBy = j.CreatedBy,
                    Lines = j.Lines.ToList()
                }),
            cancellationToken)
            .ConfigureAwait(false);

        if (original is null)
        {
            return AppResponses.NotFound<Guid>($"Journal {originalReference} is not in the ledger yet, so it cannot be reversed. Post it, then retry.");
        }

        if (original.ReversalOfJournalId is not null)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("A reversal cannot be reversed."));
        }

        // Journals posted before modules were recorded have none; their reference still belongs to the module that asks.
        if (original.Status != JournalStatus.Posted
            || (original.SourceModule is { } owner && !string.Equals(owner, module, StringComparison.Ordinal))
            || (original.SourceModule is null && original.CreatedBy != ICurrentActorProvider.SystemActor))
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule($"Journal {originalReference} was not posted by {ModuleTitle(module)}."));
        }

        return await SaveJournalAsync(
            referenceNumber,
            description,
            transactionDate,
            Swap(original.Lines),
            createdBy,
            new Purpose(JournalStatus.Posted, ReversalOfJournalId: original.Id, SourceModule: module),
            cancellationToken)
            .ConfigureAwait(false);
    }

    private static IEnumerable<CreateJournalEntryRequest> Swap(IEnumerable<JournalLine> lines) =>
        lines.Select(line => new CreateJournalEntryRequest
        {
            AccountId = line.AccountId,
            Description = line.Description,
            Debit = line.Credit,
            Credit = line.Debit,
            BranchId = line.BranchId,
            CostCenterId = line.CostCenterId
        });

    /// <summary>Why this journal can never be reversed here, or null. Whether it already has a reversal is checked when one is saved.</summary>
    private static AppError? FindReversalProblem(Journal journal)
    {
        if (journal.ReversalOfJournalId is not null)
        {
            return AppError.BusinessRule("A reversal cannot be reversed. Enter the original journal again under a new reference.");
        }

        if (journal.Status != JournalStatus.Posted)
        {
            return AppError.Conflict("Only a posted journal can be reversed.");
        }

        if (journal.Kind == JournalKind.Opening)
        {
            return AppError.BusinessRule("Opening balances cannot be reversed.");
        }

        if (journal.SourceModule is { } module)
        {
            var area = ModuleTitle(module);
            return AppError.BusinessRule($"This journal was posted by {area}, so only {area} can reverse it.");
        }

        return journal.Approvals.Count == 0
            ? AppError.BusinessRule("Only journals that staff entered and someone approved can be reversed here.")
            : null;
    }

    /// <summary>A module key as people read it: "banking" is Banking.</summary>
    internal static string ModuleTitle(string moduleKey) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(moduleKey);

    /// <summary>What a journal is saved as, and the journal it corrects or cancels.</summary>
    private sealed record Purpose(
        JournalStatus Status,
        Guid? SupersedesJournalId = null,
        Guid? ReversalOfJournalId = null,
        string? SourceModule = null);

    internal const string AlreadyReversed = "The journal already has a reversal that is posted or awaiting approval.";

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
        Purpose purpose,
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
                    ReversalOfJournalId = j.ReversalOfJournalId,
                    Lines = j.Lines.ToList()
                }),
            cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            if (existing.Status is JournalStatus.Rejected or JournalStatus.Withdrawn)
            {
                return AppResponses.Conflict<Guid>(
                    "A rejected or withdrawn journal has this reference. Use a new reference.");
            }

            var expected = lines.Select(e => (e.AccountId, e.BranchId, e.CostCenterId, e.Debit, e.Credit)).Order().ToArray();
            var actual = existing.Lines.Select(e => (e.AccountId, e.BranchId, e.CostCenterId, e.Debit, e.Credit)).Order().ToArray();

            // A repeat of the same entry returns the journal already there, posted or still awaiting approval.
            if (!(existing.Status == purpose.Status || (purpose.Status == JournalStatus.PendingApproval && existing.Status == JournalStatus.Posted))
                || existing.ReversalOfJournalId != purpose.ReversalOfJournalId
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

        // A reversal goes back to the branches of its original, even one that has closed since.
        if (purpose.ReversalOfJournalId is null
            && await CheckBranchesAsync(branches, lines.Select(line => line.BranchId), cancellationToken).ConfigureAwait(false) is { } branchRefusal)
        {
            return AppResponses.Failure<Guid>(branchRefusal);
        }

        var journal = Journal.Create(tenantId, referenceNumber, description, transactionDate, createdBy);
        journal.SupersedesJournalId = purpose.SupersedesJournalId;
        journal.ReversalOfJournalId = purpose.ReversalOfJournalId;
        journal.SourceModule = ModuleKeys.NormalizeOptional(purpose.SourceModule);

        if (purpose.ReversalOfJournalId is not null)
        {
            journal.Kind = JournalKind.Correction;
        }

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

        journal.Status = purpose.Status;

        if (purpose.Status == JournalStatus.PendingApproval)
        {
            // Fixed now, so a later change of policy never changes a journal already submitted.
            var policy = await uow.JournalApprovalPolicyRepository.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
            var band = (policy ?? JournalApprovalPolicyVersion.CreateDefault(tenantId, default, createdBy)).BandFor(totalDebit);
            journal.ApprovalPolicyVersionId = policy?.Id;
            journal.RequiredApprovals = band.RequiredApprovals;
            journal.RequiredSeniorApprovals = band.RequiredSeniorApprovals;
        }

        return await uow.ExecuteInTransactionAsync(() => SaveAsync(journal, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    private async Task<AppResponse<Guid>> SaveAsync(Journal journal, CancellationToken cancellationToken)
    {
        if (journal.SupersedesJournalId is { } supersededId)
        {
            var superseded = await uow.JournalRepository.FirstOrDefaultAsync(
                q => q.Where(j => j.Id == supersededId).Select(j => new { j.Status, j.ReversalOfJournalId }),
                cancellationToken)
                .ConfigureAwait(false);

            if (superseded is null)
            {
                return AppResponses.NotFound<Guid>("The journal being corrected could not be found.");
            }

            if (superseded.ReversalOfJournalId is not null)
            {
                return AppResponses.Conflict<Guid>("A refused reversal is not corrected. Reverse the original journal again.");
            }

            if (superseded.Status is not (JournalStatus.Rejected or JournalStatus.Withdrawn))
            {
                return AppResponses.Conflict<Guid>("Only a rejected or withdrawn journal can be corrected.");
            }

            if (await uow.JournalRepository.AnyAsync(j => j.SupersedesJournalId == supersededId, cancellationToken).ConfigureAwait(false))
            {
                return AppResponses.Conflict<Guid>("The journal has already been corrected.");
            }
        }

        // The unique index settles two people reversing at the same moment.
        if (journal.ReversalOfJournalId is { } reversedId
            && await uow.JournalRepository
                .AnyAsync(
                    j => j.ReversalOfJournalId == reversedId && j.Status != JournalStatus.Rejected && j.Status != JournalStatus.Withdrawn,
                    cancellationToken)
                .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>(AlreadyReversed);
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
