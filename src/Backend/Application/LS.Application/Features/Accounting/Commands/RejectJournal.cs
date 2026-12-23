using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>
/// Rejects a journal awaiting approval, with a reason. It never reaches the books; a corrected journal is entered
/// again under a new reference. Anyone who may review the journal can reject it at any step, and the
/// approvals it already has are kept.
/// </summary>
public sealed record RejectJournalCommand(Guid JournalId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RejectJournalCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IBranchDirectory branches,
    IActorPermissions permissions,
    TimeProvider clock) : IRequestHandler<RejectJournalCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(RejectJournalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(() => RejectAsync(command, cancellationToken), cancellationToken);

    private async Task<AppResponse<bool>> RejectAsync(RejectJournalCommand command, CancellationToken cancellationToken)
    {
        var journal = await unitOfWork.JournalRepository.HoldForApprovalAsync(command.JournalId, cancellationToken).ConfigureAwait(false);

        if (journal is null)
        {
            return AppResponses.NotFound<bool>("Journal not found.");
        }

        var actor = actorProvider.ActorId;

        var reviewer = await JournalReviewer.LoadAsync(unitOfWork, branches, permissions, actor, cancellationToken).ConfigureAwait(false);

        if (reviewer.FindReviewProblem(ReviewedJournal.From(journal)) is { } problem)
        {
            return AppResponses.Failure<bool>(problem);
        }

        if (journal.Status != JournalStatus.PendingApproval)
        {
            return AppResponses.Conflict<bool>("Only a journal awaiting approval can be rejected.");
        }

        var rejected = await unitOfWork.JournalRepository
            .TryReviewAsync(journal.Id, JournalStatus.Rejected, actor, clock.GetUtcNow(), command.Reason.Trim(), cancellationToken)
            .ConfigureAwait(false);

        return rejected
            ? AppResponses.Success("Journal rejected.", true)
            : AppResponses.Conflict<bool>("The journal was reviewed or withdrawn first.");
    }
}
