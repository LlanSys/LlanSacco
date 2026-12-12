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
    public async Task<AppResponse<bool>> Handle(RejectJournalCommand command, CancellationToken cancellationToken)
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

        journal.Status = JournalStatus.Rejected;
        journal.ReviewedBy = actor;
        journal.ReviewedAt = clock.GetUtcNow();
        journal.RejectionReason = command.Reason.Trim();
        await unitOfWork.JournalRepository.UpdateAsync(journal, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Journal rejected.", true);
    }
}
