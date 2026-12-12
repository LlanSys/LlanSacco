using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.SharedKernel.Features.Accounting.Dtos;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>Reads journals entered by staff with their lines, and the references of their corrections.</summary>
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
                j.ReviewedAt,
                j.RejectionReason,
                j.SupersedesJournalId,
                j.Lines
                    .OrderByDescending(l => l.Debit)
                    .ThenBy(l => l.Account.AccountCode)
                    .Select(l => new JournalLineResponse(
                        l.AccountId,
                        l.Account.AccountCode,
                        l.Account.AccountName,
                        l.Description,
                        l.Debit,
                        l.Credit))
                    .ToList())),
            cancellationToken);

    /// <summary>The references of the journals these ones correct.</summary>
    public static async Task<Dictionary<Guid, string>> CorrectedReferencesAsync(
        IAccountingUnitOfWork unitOfWork,
        IEnumerable<JournalReviewRow> rows,
        CancellationToken cancellationToken)
    {
        var ids = rows.Where(r => r.SupersedesJournalId.HasValue).Select(r => r.SupersedesJournalId!.Value).Distinct().ToArray();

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
