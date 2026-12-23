using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.SharedKernel.Features.Accounting.Dtos;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>Reads journals with their lines, and the references of the journals they are linked to.</summary>
internal static class JournalReviewRows
{
    public static Task<List<JournalReviewRow>> ListAsync(
        IAccountingUnitOfWork unitOfWork,
        Func<IQueryable<Journal>, IQueryable<Journal>> filter,
        CancellationToken cancellationToken) =>
        unitOfWork.JournalRepository.ListAsync(
            q => filter(q).Select(j => new JournalReviewRow(
                j.Id,
                j.ReferenceNumber,
                j.Description,
                j.TransactionDate,
                j.Status,
                j.CreatedBy,
                j.CreatedAt,
                j.ReviewedBy,
                j.ReviewedAt,
                j.RejectionReason,
                j.WithdrawnAt,
                j.WithdrawalReason,
                j.SupersedesJournalId,
                j.ReversalOfJournalId,
                j.Kind,
                j.SourceModule,
                j.ApprovalPolicyVersionId,
                j.RequiredApprovals,
                j.RequiredSeniorApprovals,
                j.Approvals.Any(),
                j.Lines
                    .OrderByDescending(l => l.Debit)
                    .ThenBy(l => l.Account.AccountCode)
                    .Select(l => new JournalLineResponse(
                        l.AccountId,
                        l.Account.AccountCode,
                        l.Account.AccountName,
                        l.Description,
                        l.Debit,
                        l.Credit,
                        l.BranchId,
                        null))
                    .ToList())),
            cancellationToken);

    /// <summary>Names the branch of every line that has one, through the Shared branch directory.</summary>
    public static async Task NameBranchesAsync(
        IBranchDirectory branches,
        IEnumerable<JournalReviewRow> rows,
        CancellationToken cancellationToken)
    {
        var list = rows.ToList();
        var ids = list.SelectMany(r => r.Lines).Select(l => l.BranchId).OfType<Guid>().Distinct().ToArray();

        if (ids.Length == 0)
        {
            return;
        }

        var found = await branches.GetAsync(ids, cancellationToken).ConfigureAwait(false);

        foreach (var lines in list.Select(r => r.Lines))
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].BranchId is { } id && found.TryGetValue(id, out var branch))
                {
                    lines[i] = lines[i] with { BranchName = $"{branch.Code} - {branch.Name}" };
                }
            }
        }
    }

    /// <summary>The references of these journals, such as the ones a page of rows corrects or reverses.</summary>
    public static async Task<Dictionary<Guid, string>> ReferencesAsync(
        IAccountingUnitOfWork unitOfWork,
        IEnumerable<Guid?> journalIds,
        CancellationToken cancellationToken)
    {
        var ids = journalIds.OfType<Guid>().Distinct().ToArray();

        if (ids.Length == 0)
        {
            return [];
        }

        var found = await unitOfWork.JournalRepository.ListAsync(
            q => q.Where(j => ids.Contains(j.Id)).Select(j => new { j.Id, j.ReferenceNumber }),
            cancellationToken)
            .ConfigureAwait(false);

        return found.ToDictionary(j => j.Id, j => j.ReferenceNumber);
    }

    /// <summary>The approvals of these journals, first to last. A rejected or withdrawn journal keeps those it had.</summary>
    public static async Task<ILookup<Guid, JournalApproval>> ApprovalsAsync(
        IAccountingUnitOfWork unitOfWork,
        IEnumerable<JournalReviewRow> rows,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. rows.Select(row => row.Id)];
        var found = ids.Length == 0
            ? []
            : await unitOfWork.JournalApprovalRepository
                .ListAsync(q => q.Where(a => ids.Contains(a.JournalId)).OrderBy(a => a.ApprovedAt).ThenBy(a => a.Id), cancellationToken)
                .ConfigureAwait(false);

        return found.ToLookup(approval => approval.JournalId);
    }

    /// <summary>What decides who may approve a journal, and how far its approval has come.</summary>
    public static ReviewedJournal ToReviewed(JournalReviewRow row, IEnumerable<JournalApproval> approvals) => new(
        row.CreatedBy,
        row.Amount,
        row.ApprovalPolicyVersionId,
        row.RequiredApprovals ?? 1,
        row.RequiredSeniorApprovals ?? 0,
        [.. row.Lines.Select(line => line.BranchId)],
        [.. approvals]);

    /// <summary>For each of these journals that has been corrected, the reference of its correction.</summary>
    public static async Task<Dictionary<Guid, string>> CorrectionReferencesAsync(
        IAccountingUnitOfWork unitOfWork,
        IEnumerable<JournalReviewRow> rows,
        CancellationToken cancellationToken)
    {
        Guid?[] ids = [.. rows.Select(r => (Guid?)r.Id)];

        if (ids.Length == 0)
        {
            return [];
        }

        var found = await unitOfWork.JournalRepository.ListAsync(
            q => q.Where(j => ids.Contains(j.SupersedesJournalId)).Select(j => new { Corrects = j.SupersedesJournalId!.Value, j.ReferenceNumber }),
            cancellationToken)
            .ConfigureAwait(false);

        return found.ToDictionary(j => j.Corrects, j => j.ReferenceNumber);
    }
}
