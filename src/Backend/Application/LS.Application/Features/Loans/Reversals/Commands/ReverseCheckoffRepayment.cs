using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Loans.Reversals.Services;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Loans.Reversals.Commands;

/// <summary>
/// Reverses a repayment that checkoff made. CheckOff sends it once a reversal is approved there; no endpoint does. Sending it
/// again changes nothing more. When guarantors are involved, <c>CheckoffRepaymentReversalFinished</c> follows.
/// </summary>
/// <param name="ReceiptNumber">The receipt number checkoff gave.</param>
/// <param name="RequestedBy">Who asked for the reversal in CheckOff.</param>
public sealed record ReverseCheckoffRepaymentCommand(string ReceiptNumber, string Reason, string RequestedBy)
    : IRequest<AppResponse<CheckoffPaymentState>>, INoCacheInvalidation;

internal sealed class ReverseCheckoffRepaymentCommandHandler(
    ILoansUnitOfWork unitOfWork,
    LoanReversalPlanner planner,
    LoanReversalCompletion completion,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<ReverseCheckoffRepaymentCommand, AppResponse<CheckoffPaymentState>>
{
    public Task<AppResponse<CheckoffPaymentState>> Handle(ReverseCheckoffRepaymentCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => ReverseAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<CheckoffPaymentState>> ReverseAsync(
        ReverseCheckoffRepaymentCommand command, CancellationToken cancellationToken)
    {
        var repayment = CheckoffPayments.IsCheckoff(command.ReceiptNumber)
            ? await unitOfWork.LoanRepaymentRepository
                .FirstOrDefaultAsync(r => r.ReceiptNumber == command.ReceiptNumber, cancellationToken)
                .ConfigureAwait(false)
            : null;

        if (repayment is null)
        {
            return AppResponses.NotFound<CheckoffPaymentState>("Payment not found.");
        }

        if (repayment.ReversedAt is not null)
        {
            return Done(CheckoffPaymentState.Reversed);
        }

        var reference = LoanJournals.RepaymentReference(repayment);

        if (await unitOfWork.LoanReversalRepository
            .AnyAsync(r => r.JournalReference == reference && r.Status == LoanReversalStatus.WaitingForBanking, cancellationToken)
            .ConfigureAwait(false))
        {
            return Done(CheckoffPaymentState.WaitingForBanking);
        }

        var planned = await planner
            .PlanAsync(LoanTransactionKind.Repayment, repayment.Id, cancellationToken, isForCheckoff: true)
            .ConfigureAwait(false);

        if (!planned.IsSuccess || planned.Data is not { } plan)
        {
            return AppResponses.Failure<CheckoffPaymentState>(planned.Error!);
        }

        var reversal = new LoanReversal
        {
            TenantId = tenantProvider.TenantId,
            Kind = plan.Kind,
            LoanId = plan.Loan.Id,
            TransactionId = repayment.Id,
            JournalReference = plan.JournalReference,
            MemberId = plan.Loan.MemberId,
            Amount = plan.Amount,
            TransactionAt = plan.RecordedAt,
            PostedBy = plan.PostedBy,
            Reason = command.Reason,
            RequestedInCheckoffBy = command.RequestedBy,
            CreatedBy = actorProvider.ActorId
        };

        await unitOfWork.LoanReversalRepository.CreateAsync(reversal, cancellationToken).ConfigureAwait(false);
        return Done(
            await completion.ApproveAsync(reversal, plan, actorProvider.ActorId, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false)
                ? CheckoffPaymentState.Reversed
                : CheckoffPaymentState.WaitingForBanking);
    }

    private static AppResponse<CheckoffPaymentState> Done(CheckoffPaymentState state) => AppResponses.Success(state);
}
