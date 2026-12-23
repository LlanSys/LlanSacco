using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>
/// Records one approval of a journal entered by staff, and posts the journal once it has every approval its amount needs.
/// The preparer and all approvers are different people, and the books must still be open on the journal's date. Each line's
/// branch must still be active, except in a reversal, which goes back to the branches of its original.
/// </summary>
public sealed record ApproveJournalCommand(Guid JournalId) : IRequest<AppResponse<JournalApprovalProgressResponse>>, INoCacheInvalidation;

internal sealed class ApproveJournalCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IBranchDirectory branches,
    IActorPermissions permissions,
    TimeProvider clock) : IRequestHandler<ApproveJournalCommand, AppResponse<JournalApprovalProgressResponse>>
{
    public Task<AppResponse<JournalApprovalProgressResponse>> Handle(ApproveJournalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(() => ApproveAsync(command.JournalId, cancellationToken), cancellationToken);

    private async Task<AppResponse<JournalApprovalProgressResponse>> ApproveAsync(Guid journalId, CancellationToken cancellationToken)
    {
        // Held until the journal is saved, so a year cannot be locked between this check and the save.
        await unitOfWork.LedgerLockRepository.HoldForPostingAsync(cancellationToken).ConfigureAwait(false);

        // Held too, so the next approver waits here and then counts this approval.
        var journal = await unitOfWork.JournalRepository.HoldForApprovalAsync(journalId, cancellationToken).ConfigureAwait(false);

        if (journal is null)
        {
            return AppResponses.NotFound<JournalApprovalProgressResponse>("Journal not found.");
        }

        var actor = actorProvider.ActorId;
        var reviewer = await JournalReviewer.LoadAsync(unitOfWork, branches, permissions, actor, cancellationToken).ConfigureAwait(false);
        var reviewed = ReviewedJournal.From(journal);

        if (reviewer.FindReviewProblem(reviewed) is { } problem)
        {
            return AppResponses.Failure<JournalApprovalProgressResponse>(problem);
        }

        if (journal.Status != JournalStatus.PendingApproval)
        {
            return AppResponses.Conflict<JournalApprovalProgressResponse>("Only a journal awaiting approval can be approved.");
        }

        if (journal.RequiredApprovals is null)
        {
            return AppResponses.Failure<JournalApprovalProgressResponse>(
                AppError.BusinessRule("This journal has no approval requirement recorded. Ask its preparer to withdraw it and enter it again."));
        }

        if (await unitOfWork.LedgerLockRepository.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false) is { } lockedThrough
            && KenyaTime.DateOf(journal.TransactionDate) <= lockedThrough)
        {
            return LedgerService.BooksLocked<JournalApprovalProgressResponse>(lockedThrough);
        }

        if (journal.ReversalOfJournalId is null
            && await LedgerService.CheckBranchesAsync(branches, reviewed.Branches, cancellationToken).ConfigureAwait(false) is { } branchRefusal)
        {
            return AppResponses.Failure<JournalApprovalProgressResponse>(branchRefusal);
        }

        var decision = reviewer.Decide(reviewed);

        if (decision.Refusal is { } refusal)
        {
            return AppResponses.Failure<JournalApprovalProgressResponse>(refusal);
        }

        var now = clock.GetUtcNow();

        if (decision.CompletesJournal
            && !await unitOfWork.JournalRepository
                .TryReviewAsync(journal.Id, JournalStatus.Posted, actor, now, null, cancellationToken)
                .ConfigureAwait(false))
        {
            return AppResponses.Conflict<JournalApprovalProgressResponse>("The journal was reviewed or withdrawn first.");
        }

        await unitOfWork.JournalApprovalRepository.CreateAsync(
            new JournalApproval
            {
                TenantId = journal.TenantId,
                JournalId = journal.Id,
                ApproverId = actor,
                CountedAsSenior = decision.CountsAsSenior,
                ApprovedAt = now,
                CreatedBy = actor
            },
            cancellationToken)
            .ConfigureAwait(false);

        var progress = new JournalApprovalProgressResponse(decision.CompletesJournal, reviewed.Approvals.Count + 1, reviewed.RequiredApprovals);
        return AppResponses.Success(
            progress.Posted
                ? "Journal approved and posted."
                : $"Approval recorded, {progress.Approvals} of {progress.RequiredApprovals}.",
            progress);
    }
}
