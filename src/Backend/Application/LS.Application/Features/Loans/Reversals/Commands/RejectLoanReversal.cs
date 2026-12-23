using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Loans.Reversals.Commands;

/// <summary>Refuses a reversal, with a reason. The transaction stands, and its reversal can be requested again.</summary>
public sealed record RejectLoanReversalCommand(Guid ReversalId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RejectLoanReversalCommandHandler(
    ILoansUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<RejectLoanReversalCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(RejectLoanReversalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => RejectAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> RejectAsync(RejectLoanReversalCommand command, CancellationToken cancellationToken)
    {
        var reversal = await unitOfWork.LoanReversalRepository
            .FirstOrDefaultAsync(r => r.Id == command.ReversalId, cancellationToken)
            .ConfigureAwait(false);

        if (reversal is null)
        {
            return AppResponses.NotFound<bool>("Reversal request not found.");
        }

        var actor = actorProvider.ActorId;

        if (LoanReversalRules.WhyCannotDecide(reversal, actor) is { } problem)
        {
            return AppResponses.Failure<bool>(problem);
        }

        reversal.Reject(actor, clock.GetUtcNow(), command.Reason.Trim());
        await unitOfWork.LoanReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Reversal rejected.", true);
    }
}
