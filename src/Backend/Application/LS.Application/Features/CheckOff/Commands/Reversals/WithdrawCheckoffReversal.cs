using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Services;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Reversals;

/// <summary>The person who asked for a reversal takes the request back, with a reason.</summary>
public sealed record WithdrawCheckoffReversalCommand(Guid ReversalId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class WithdrawCheckoffReversalCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    CheckoffReversalDecisions decisions,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<WithdrawCheckoffReversalCommand, AppResponse<bool>>
{
    // A retry reads everything again, so of two people deciding at once the second sees the first one's decision.
    public Task<AppResponse<bool>> Handle(WithdrawCheckoffReversalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => DecideAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> DecideAsync(WithdrawCheckoffReversalCommand command, CancellationToken cancellationToken)
    {
        if (await decisions.FindAsync(command.ReversalId, cancellationToken).ConfigureAwait(false) is not var (reversal, _, _))
        {
            return AppResponses.NotFound<bool>("Reversal request not found.");
        }

        var actor = actorProvider.ActorId;

        if (!reversal.IsRequestedBy(actor))
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("Only the person who asked for the reversal can withdraw it."));
        }

        if (reversal.Status != CheckoffReversalStatus.Pending)
        {
            return AppResponses.Conflict<bool>("This request has already been decided.");
        }

        reversal.Withdraw(actor, clock.GetUtcNow(), command.Reason.Trim());
        await decisions.DropAsync(reversal, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Request withdrawn.", true);
    }
}
