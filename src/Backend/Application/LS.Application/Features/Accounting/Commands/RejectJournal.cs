using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>
/// Rejects a journal awaiting approval, with a reason. It never reaches the books; a corrected journal is entered
/// again under a new reference. Like approval, it needs someone other than the preparer.
/// </summary>
public sealed record RejectJournalCommand(Guid JournalId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RejectJournalCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<RejectJournalCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(RejectJournalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(() => RejectAsync(command, cancellationToken), cancellationToken);

    private async Task<AppResponse<bool>> RejectAsync(RejectJournalCommand command, CancellationToken cancellationToken)
    {
        var journal = await unitOfWork.JournalRepository.FindByIdAsync(command.JournalId, cancellationToken).ConfigureAwait(false);

        if (journal is null)
        {
            return AppResponses.NotFound<bool>("Journal not found.");
        }

        var actor = actorProvider.ActorId;

        if (string.Equals(actor, journal.CreatedBy, StringComparison.OrdinalIgnoreCase))
        {
            return AppResponses.Failure<bool>(
                AppError.Forbidden("The journal requires an independent reviewer; the preparer cannot reject it."));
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
