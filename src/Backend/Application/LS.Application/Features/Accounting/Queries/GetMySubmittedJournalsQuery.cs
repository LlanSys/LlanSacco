using LS.Application.Contracts.Interfaces.Common;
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

/// <summary>
/// The journals the signed-in user entered for approval, newest first: awaiting approval, rejected or withdrawn
/// with the reason, or posted. System postings made in the user's name are not included.
/// </summary>
public sealed record GetMySubmittedJournalsQuery : IRequest<AppResponse<IReadOnlyList<SubmittedJournalResponse>>>, IUncachedQuery
{
    /// <summary>The most journals returned; the oldest beyond it are left out.</summary>
    public const int Limit = 500;

    string IUncachedQuery.CacheBypassReason => "A preparer checks for approvals and rejections as they happen.";
}

internal sealed class GetMySubmittedJournalsQueryHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IBranchDirectory branches,
    IActorNames actors)
    : IRequestHandler<GetMySubmittedJournalsQuery, AppResponse<IReadOnlyList<SubmittedJournalResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<SubmittedJournalResponse>>> Handle(
        GetMySubmittedJournalsQuery request,
        CancellationToken cancellationToken)
    {
        var actor = actorProvider.ActorId;

        // A journal entered for approval is pending, rejected or withdrawn, or was posted by its approvers. System postings are
        // posted without any.
        var rows = await JournalReviewRows.ListAsync(
            unitOfWork,
            q => q.Where(j => j.CreatedBy == actor
                && (j.Status == JournalStatus.PendingApproval
                    || j.Status == JournalStatus.Rejected
                    || j.Status == JournalStatus.Withdrawn
                    || j.Approvals.Any()))
                .OrderByDescending(j => j.CreatedAt)
                .ThenByDescending(j => j.Id)
                .Take(GetMySubmittedJournalsQuery.Limit),
            cancellationToken)
            .ConfigureAwait(false);

        await JournalReviewRows.NameBranchesAsync(branches, rows, cancellationToken).ConfigureAwait(false);
        var references = await JournalReviewRows
            .ReferencesAsync(unitOfWork, rows.SelectMany(row => new[] { row.SupersedesJournalId, row.ReversalOfJournalId }), cancellationToken)
            .ConfigureAwait(false);

        var correctedBy = await JournalReviewRows.CorrectionReferencesAsync(unitOfWork, rows, cancellationToken).ConfigureAwait(false);

        var approvals = await JournalReviewRows.ApprovalsAsync(unitOfWork, rows, cancellationToken).ConfigureAwait(false);
        var names = await actors
            .GetAsync(approvals.SelectMany(journal => journal).Select(approval => approval.ApproverId), cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success<IReadOnlyList<SubmittedJournalResponse>>(
        [
            .. rows.Select(row => new SubmittedJournalResponse(
                row.Id,
                row.ReferenceNumber,
                row.Description,
                row.TransactionDate,
                row.Amount,
                row.Status.ToString(),
                row.CreatedAt,
                row.ReviewedAt,
                row.RejectionReason,
                row.WithdrawnAt,
                row.WithdrawalReason,
                row.SupersedesJournalId is { } corrected ? references.GetValueOrDefault(corrected) : null,
                correctedBy.GetValueOrDefault(row.Id),
                row.ReversalOfJournalId is { } reversed ? references.GetValueOrDefault(reversed) : null,
                row.RequiredApprovals ?? 1,
                JournalReviewRows.ToReviewed(row, approvals[row.Id]).SeniorApprovalsNeeded,
                [.. approvals[row.Id].Select(approval => new JournalApprovalResponse(names[approval.ApproverId], approval.ApprovedAt, approval.CountedAsSenior))],
                row.Lines))
        ]);
    }
}
