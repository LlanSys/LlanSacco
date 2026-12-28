using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Services;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Reversals;

/// <summary>Refuses a reversal, with a reason. What was posted stands, and its reversal can be requested again.</summary>
public sealed record RejectCheckoffReversalCommand(Guid ReversalId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RejectCheckoffReversalCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    CheckoffReversalDecisions decisions,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<RejectCheckoffReversalCommand, AppResponse<bool>>
{
    // A retry reads everything again, so of two people deciding at once the second sees the first one's decision.
    public Task<AppResponse<bool>> Handle(RejectCheckoffReversalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => DecideAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> DecideAsync(RejectCheckoffReversalCommand command, CancellationToken cancellationToken)
    {
        if (await decisions.FindAsync(command.ReversalId, cancellationToken).ConfigureAwait(false) is not var (reversal, batch, payment))
        {
            return AppResponses.NotFound<bool>("Reversal request not found.");
        }

        var actor = actorProvider.ActorId;

        if (CheckoffReversalRules.WhyCannotDecide(reversal, batch, payment, actor) is { } problem)
        {
            return AppResponses.Failure<bool>(problem);
        }

        reversal.Reject(actor, clock.GetUtcNow(), command.Reason.Trim());
        await decisions.DropAsync(reversal, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Reversal rejected.", true);
    }
}
