using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Application.Utilities;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>Journals entered by staff that wait for approval, oldest first.</summary>
public sealed record GetPendingJournalsQuery : IRequest<AppResponse<IReadOnlyList<PendingJournalResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The approval queue changes with every submission, approval and rejection.";
}

internal sealed class GetPendingJournalsQueryHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IBranchDirectory branches,
    IActorPermissions permissions,
    IActorNames actors)
    : IRequestHandler<GetPendingJournalsQuery, AppResponse<IReadOnlyList<PendingJournalResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<PendingJournalResponse>>> Handle(
        GetPendingJournalsQuery request,
        CancellationToken cancellationToken)
    {
        var actor = actorProvider.ActorId;
        var rows = await JournalReviewRows.ListAsync(
            unitOfWork,
            q => q.Where(j => j.Status == JournalStatus.PendingApproval).OrderBy(j => j.CreatedAt).ThenBy(j => j.Id),
            cancellationToken)
            .ConfigureAwait(false);

        await JournalReviewRows.NameBranchesAsync(branches, rows, cancellationToken).ConfigureAwait(false);
        var references = await JournalReviewRows
            .ReferencesAsync(unitOfWork, rows.SelectMany(row => new[] { row.SupersedesJournalId, row.ReversalOfJournalId }), cancellationToken)
            .ConfigureAwait(false);

        var approvals = await JournalReviewRows.ApprovalsAsync(unitOfWork, rows, cancellationToken).ConfigureAwait(false);
        var names = await actors
            .GetAsync(approvals.SelectMany(journal => journal).Select(approval => approval.ApproverId), cancellationToken)
            .ConfigureAwait(false);

        var reviewer = await JournalReviewer.LoadAsync(unitOfWork, branches, permissions, actor, cancellationToken).ConfigureAwait(false);

        return AppResponses.Success<IReadOnlyList<PendingJournalResponse>>(
        [
            .. rows.Select(row =>
            {
                var journal = JournalReviewRows.ToReviewed(row, approvals[row.Id]);

                return new PendingJournalResponse(
                    row.Id,
                    row.ReferenceNumber,
                    row.Description,
                    row.TransactionDate,
                    row.Amount,
                    row.CreatedBy,
                    row.CreatedAt,
                    string.Equals(row.CreatedBy, actor, StringComparison.OrdinalIgnoreCase),
                    row.SupersedesJournalId is { } corrected ? references.GetValueOrDefault(corrected) : null,
                    row.ReversalOfJournalId is { } reversed ? references.GetValueOrDefault(reversed) : null,
                    journal.RequiredApprovals,
                    journal.SeniorApprovalsNeeded,
                    [.. journal.Approvals.Select(approval => new JournalApprovalResponse(names[approval.ApproverId], approval.ApprovedAt, approval.CountedAsSenior))],
                    reviewer.Decide(journal).Refusal?.Message,
                    reviewer.FindReviewProblem(journal) is null,
                    row.Lines);
            })
        ]);
    }
}
