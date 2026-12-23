using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>
/// The preparer recalls a journal still awaiting approval, with a reason. It never reaches the books, and a corrected
/// journal is entered under a new reference. Allowed in a locked year too, because nothing is posted.
/// </summary>
public sealed record WithdrawJournalCommand(Guid JournalId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class WithdrawJournalCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<WithdrawJournalCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(WithdrawJournalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(() => WithdrawAsync(command, cancellationToken), cancellationToken);

    private async Task<AppResponse<bool>> WithdrawAsync(WithdrawJournalCommand command, CancellationToken cancellationToken)
    {
        var journal = await unitOfWork.JournalRepository.FindByIdAsync(command.JournalId, cancellationToken).ConfigureAwait(false);

        if (journal is null)
        {
            return AppResponses.NotFound<bool>("Journal not found.");
        }

        var actor = actorProvider.ActorId;

        if (!string.Equals(actor, journal.CreatedBy, StringComparison.OrdinalIgnoreCase))
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("Only the person who prepared the journal can withdraw it."));
        }

        if (journal.Status != JournalStatus.PendingApproval)
        {
            return AppResponses.Conflict<bool>("Only a journal awaiting approval can be withdrawn.");
        }

        var withdrawn = await unitOfWork.JournalRepository
            .TryWithdrawAsync(journal.Id, actor, clock.GetUtcNow(), command.Reason.Trim(), cancellationToken)
            .ConfigureAwait(false);

        return withdrawn
            ? AppResponses.Success("Journal withdrawn.", true)
            : AppResponses.Conflict<bool>("The journal was reviewed before it could be withdrawn.");
    }
}
