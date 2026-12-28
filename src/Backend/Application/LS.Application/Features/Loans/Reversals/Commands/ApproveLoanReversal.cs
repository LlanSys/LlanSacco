using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Loans.Reversals.Services;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Loans.Reversals.Commands;

/// <summary>
/// Approves a reversal. One that leaves the guarantors alone is carried out now. Otherwise Banking changes their savings
/// first, and the loan is locked until it answers; the loan and the ledger change when it confirms.
/// </summary>
public sealed record ApproveLoanReversalCommand(Guid ReversalId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ApproveLoanReversalCommandHandler(
    ILoansUnitOfWork unitOfWork,
    LoanReversalPlanner planner,
    LoanReversalCompletion completion,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<ApproveLoanReversalCommand, AppResponse<bool>>
{
    // A retry reads everything again, so of two people deciding at once the second sees the first one's decision.
    public Task<AppResponse<bool>> Handle(ApproveLoanReversalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => ApproveAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> ApproveAsync(ApproveLoanReversalCommand command, CancellationToken cancellationToken)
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

        var planned = await planner.PlanAsync(reversal.Kind, reversal.TransactionId, cancellationToken).ConfigureAwait(false);

        if (!planned.IsSuccess || planned.Data is not { } plan)
        {
            return AppResponses.Failure<bool>(planned.Error!);
        }

        // The loan was paid out again since, so this request is about the earlier disbursement.
        if (!string.Equals(plan.JournalReference, reversal.JournalReference, StringComparison.Ordinal))
        {
            return AppResponses.Conflict<bool>(LoanReversalRules.AlreadyReversed);
        }

        return await completion.ApproveAsync(reversal, plan, actor, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false)
            ? AppResponses.Success("Transaction reversed.", true)
            : AppResponses.Success("Approved. The loan changes once Banking confirms the guarantors' savings.", true);
    }
}
