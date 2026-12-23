using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Loans.Reversals.Commands;

/// <summary>The person who asked for a reversal takes the request back, with a reason.</summary>
public sealed record WithdrawLoanReversalCommand(Guid ReversalId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class WithdrawLoanReversalCommandHandler(
    ILoansUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<WithdrawLoanReversalCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(WithdrawLoanReversalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => WithdrawAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> WithdrawAsync(WithdrawLoanReversalCommand command, CancellationToken cancellationToken)
    {
        var reversal = await unitOfWork.LoanReversalRepository
            .FirstOrDefaultAsync(r => r.Id == command.ReversalId, cancellationToken)
            .ConfigureAwait(false);

        if (reversal is null)
        {
            return AppResponses.NotFound<bool>("Reversal request not found.");
        }

        var actor = actorProvider.ActorId;

        if (!reversal.IsRequestedBy(actor))
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("Only the person who asked for the reversal can withdraw it."));
        }

        if (reversal.Status != LoanReversalStatus.Pending)
        {
            return AppResponses.Conflict<bool>("This request has already been decided.");
        }

        reversal.Withdraw(actor, clock.GetUtcNow(), command.Reason.Trim());
        await unitOfWork.LoanReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Request withdrawn.", true);
    }
}
