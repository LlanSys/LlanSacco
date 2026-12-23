using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Application.Utilities;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>One page of the posted journals, newest first.</summary>
public sealed record GetJournalRegisterQuery(JournalRegisterRequest Request)
    : IRequest<AppResponse<PagedResponse<JournalRegisterResponse, Guid>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Journals are posted and reversed all day, and a reversal must show at once.";
}

internal sealed class GetJournalRegisterQueryHandler(
    IAccountingUnitOfWork unitOfWork,
    IBranchDirectory branches,
    IActorNames actors)
    : IRequestHandler<GetJournalRegisterQuery, AppResponse<PagedResponse<JournalRegisterResponse, Guid>>>
{
    public async Task<AppResponse<PagedResponse<JournalRegisterResponse, Guid>>> Handle(
        GetJournalRegisterQuery query,
        CancellationToken cancellationToken)
    {
        var request = query.Request;
        IQueryable<Journal> Matching(IQueryable<Journal> journals) => Filter(journals, request);

        var total = await unitOfWork.JournalRepository.CountAsync(Matching, cancellationToken).ConfigureAwait(false);
        var rows = await JournalReviewRows.ListAsync(
            unitOfWork,
            journals => Matching(journals)
                .OrderByDescending(j => j.TransactionDate)
                .ThenByDescending(j => j.CreatedAt)
                .ThenByDescending(j => j.Id)
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize),
            cancellationToken)
            .ConfigureAwait(false);

        await JournalReviewRows.NameBranchesAsync(branches, rows, cancellationToken).ConfigureAwait(false);
        var references = await JournalReviewRows
            .ReferencesAsync(unitOfWork, rows.SelectMany(row => new[] { row.SupersedesJournalId, row.ReversalOfJournalId }), cancellationToken)
            .ConfigureAwait(false);

        var reversals = await ReversalsAsync(rows, cancellationToken).ConfigureAwait(false);
        var approvals = await JournalReviewRows.ApprovalsAsync(unitOfWork, rows, cancellationToken).ConfigureAwait(false);
        var names = await actors
            .GetAsync(rows.Select(row => row.CreatedBy).Concat(approvals.SelectMany(journal => journal).Select(approval => approval.ApproverId)), cancellationToken)
            .ConfigureAwait(false);

        var pages = (total + request.PageSize - 1) / request.PageSize;
        return AppResponses.Success(new PagedResponse<JournalRegisterResponse, Guid>
        {
            Items =
            [
                .. rows.Select(row =>
                {
                    var kind = KindOf(row);
                    var refused = reversals[row.Id].Where(IsRefused).Select(reversal => reversal.ReferenceNumber);
                    var current = reversals[row.Id].FirstOrDefault(reversal => !IsRefused(reversal));

                    return new JournalRegisterResponse(
                        row.Id,
                        row.ReferenceNumber,
                        row.Description,
                        row.TransactionDate,
                        row.Amount,
                        kind.ToString(),
                        row.SourceModule is { } module ? LedgerService.ModuleTitle(module) : null,
                        names[row.CreatedBy],
                        row.CreatedAt,
                        row.IsApprovedByStaff ? string.Join(", ", approvals[row.Id].Select(approval => names[approval.ApproverId])) : null,
                        row.IsApprovedByStaff ? row.ReviewedAt : null,
                        row.SupersedesJournalId is { } corrected ? references.GetValueOrDefault(corrected) : null,
                        row.ReversalOfJournalId is { } reversed ? references.GetValueOrDefault(reversed) : null,
                        current?.ReferenceNumber,
                        current?.Status.ToString(),
                        kind == JournalRegisterKind.Manual && row.IsApprovedByStaff && current is null ? SuggestReference(row.ReferenceNumber, refused) : null,
                        row.Lines);
                })
            ],
            TotalRecords = total,
            TotalPages = pages,
            CurrentPage = request.Page,
            PageSize = request.PageSize,
            HasNextPage = request.Page < pages,
            IsFirstPage = request.Page == 1
        });
    }

    /// <summary>
    /// The original's reference with -REV, or -REV2 and so on once a refused reversal has used it up. The original's
    /// reference is shortened when the result would pass the limit of 100 characters.
    /// </summary>
    internal static string SuggestReference(string original, IEnumerable<string> used)
    {
        var taken = used.ToHashSet(StringComparer.Ordinal);

        for (var attempt = 1; ; attempt++)
        {
            var suffix = attempt == 1 ? "-REV" : $"-REV{attempt}";
            var reference = original[..Math.Min(original.Length, 100 - suffix.Length)] + suffix;

            if (!taken.Contains(reference))
            {
                return reference;
            }
        }
    }

    private IQueryable<Journal> Filter(IQueryable<Journal> journals, JournalRegisterRequest request)
    {
        journals = journals.Where(j => j.Status == JournalStatus.Posted);

        if (request.From is { } from)
        {
            var start = KenyaTime.StartOf(from);
            journals = journals.Where(j => j.TransactionDate >= start);
        }

        if (request.To is { } to)
        {
            var end = KenyaTime.EndOf(to);
            journals = journals.Where(j => j.TransactionDate <= end);
        }

        if (request.BranchId is { } branchId)
        {
            journals = journals.Where(j => j.Lines.Any(line => line.BranchId == branchId));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            journals = unitOfWork.JournalRepository.WhereAnyContains(journals, request.Search, j => j.ReferenceNumber, j => j.Description);
        }

        // The same rules as KindOf, in SQL.
        return request.Kind switch
        {
            JournalRegisterKind.Reversal => journals.Where(j => j.ReversalOfJournalId != null),
            JournalRegisterKind.Opening => journals.Where(j => j.ReversalOfJournalId == null && j.Kind == JournalKind.Opening),
            JournalRegisterKind.Manual => journals.Where(j =>
                j.ReversalOfJournalId == null && j.Kind != JournalKind.Opening && j.SourceModule == null
                && (j.Approvals.Any() || j.CreatedBy != ICurrentActorProvider.SystemActor)),
            JournalRegisterKind.System => journals.Where(j =>
                j.ReversalOfJournalId == null && j.Kind != JournalKind.Opening && (j.SourceModule != null || (!j.Approvals.Any() && j.CreatedBy == ICurrentActorProvider.SystemActor))),
            _ => journals
        };
    }

    private static JournalRegisterKind KindOf(JournalReviewRow row) => row switch
    {
        { ReversalOfJournalId: not null } => JournalRegisterKind.Reversal,
        { Kind: JournalKind.Opening } => JournalRegisterKind.Opening,
        { SourceModule: not null } or { IsApprovedByStaff: false, CreatedBy: ICurrentActorProvider.SystemActor } => JournalRegisterKind.System,
        _ => JournalRegisterKind.Manual // Staff entries from before approvals existed have no reviewer.
    };

    private static bool IsRefused(Reversal reversal) => reversal.Status is JournalStatus.Rejected or JournalStatus.Withdrawn;

    private async Task<ILookup<Guid, Reversal>> ReversalsAsync(IEnumerable<JournalReviewRow> rows, CancellationToken cancellationToken)
    {
        Guid?[] ids = [.. rows.Select(row => (Guid?)row.Id)];
        var found = ids.Length == 0
            ? []
            : await unitOfWork.JournalRepository.ListAsync(
                q => q.Where(j => ids.Contains(j.ReversalOfJournalId))
                    .Select(j => new Reversal(j.ReversalOfJournalId!.Value, j.ReferenceNumber, j.Status)),
                cancellationToken)
                .ConfigureAwait(false);

        return found.ToLookup(reversal => reversal.JournalId);
    }

    private sealed record Reversal(Guid JournalId, string ReferenceNumber, JournalStatus Status);
}
