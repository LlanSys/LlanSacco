using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Reversals.Commands;

/// <summary>Refuses a reversal, with a reason. The transaction stands, and its reversal can be requested again.</summary>
public sealed record RejectBankingReversalCommand(Guid ReversalId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RejectBankingReversalCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<RejectBankingReversalCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(RejectBankingReversalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => RejectAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> RejectAsync(RejectBankingReversalCommand command, CancellationToken cancellationToken)
    {
        var reversal = await unitOfWork.BankingReversalRepository
            .FirstOrDefaultAsync(r => r.Id == command.ReversalId, cancellationToken)
            .ConfigureAwait(false);

        if (reversal is null)
        {
            return AppResponses.NotFound<bool>("Reversal request not found.");
        }

        var actor = actorProvider.ActorId;

        if (ReversalReview.FindProblem(reversal, actor) is { } problem)
        {
            return AppResponses.Failure<bool>(problem);
        }

        reversal.Decide(BankingReversalStatus.Rejected, actor, clock.GetUtcNow(), command.Reason.Trim());
        await unitOfWork.BankingReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Reversal rejected.", true);
    }
}
