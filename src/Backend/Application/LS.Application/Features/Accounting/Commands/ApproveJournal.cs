using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>
/// Posts a journal entered by staff. The approver must not be the person who prepared it, and the books must still be
/// open on the journal's date.
/// </summary>
public sealed record ApproveJournalCommand(Guid JournalId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ApproveJournalCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<ApproveJournalCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(ApproveJournalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(() => ApproveAsync(command.JournalId, cancellationToken), cancellationToken);

    private async Task<AppResponse<bool>> ApproveAsync(Guid journalId, CancellationToken cancellationToken)
    {
        // Held until the journal is saved, so a year cannot be locked between this check and the save.
        await unitOfWork.LedgerLockRepository.HoldForPostingAsync(cancellationToken).ConfigureAwait(false);
        var journal = await unitOfWork.JournalRepository.FindByIdAsync(journalId, cancellationToken).ConfigureAwait(false);

        if (journal is null)
        {
            return AppResponses.NotFound<bool>("Journal not found.");
        }

        var actor = actorProvider.ActorId;

        if (string.Equals(actor, journal.CreatedBy, StringComparison.OrdinalIgnoreCase))
        {
            return AppResponses.Failure<bool>(
                AppError.Forbidden("The journal requires an independent approver; the preparer cannot approve it."));
        }

        if (journal.Status != JournalStatus.PendingApproval)
        {
            return AppResponses.Conflict<bool>("Only a journal awaiting approval can be approved.");
        }

        if (await unitOfWork.LedgerLockRepository.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false) is { } lockedThrough
            && KenyaTime.DateOf(journal.TransactionDate) <= lockedThrough)
        {
            return LedgerService.BooksLocked<bool>(lockedThrough);
        }

        var approved = await unitOfWork.JournalRepository
            .TryReviewAsync(journal.Id, JournalStatus.Posted, actor, clock.GetUtcNow(), null, cancellationToken)
            .ConfigureAwait(false);

        return approved
            ? AppResponses.Success("Journal approved and posted.", true)
            : AppResponses.Conflict<bool>("Someone else reviewed the journal first.");
    }
}
