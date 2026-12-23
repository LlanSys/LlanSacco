using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Loans.Reversals.Services;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.Loans.Reversals.Dtos;
using MediatR;

namespace LS.Application.Features.Loans.Reversals.Commands;

/// <summary>Asks for a loan transaction to be reversed. Nothing changes until someone else approves it.</summary>
public sealed record RequestLoanReversalCommand(RequestLoanReversalRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RequestLoanReversalCommandHandler(
    ILoansUnitOfWork unitOfWork,
    LoanReversalPlanner planner,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<RequestLoanReversalCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(RequestLoanReversalCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var request = command.Request;
        var planned = await planner
            .PlanAsync(request.Kind.ToEnum<LoanTransactionKind>(), request.TransactionId, cancellationToken)
            .ConfigureAwait(false);

        if (!planned.IsSuccess || planned.Data is not { } plan)
        {
            return AppResponses.Failure<Guid>(planned.Error!);
        }

        if (await unitOfWork.LoanReversalRepository
            .AnyAsync(
                r => r.JournalReference == plan.JournalReference
                    && (r.Status == LoanReversalStatus.Pending || r.Status == LoanReversalStatus.WaitingForBanking),
                cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>(LoanReversalRules.AlreadyRequested);
        }

        var reversal = new LoanReversal
        {
            TenantId = tenantId,
            Kind = plan.Kind,
            LoanId = plan.Loan.Id,
            TransactionId = request.TransactionId,
            JournalReference = plan.JournalReference,
            MemberId = plan.Loan.MemberId,
            Amount = plan.Amount,
            TransactionAt = plan.RecordedAt,
            PostedBy = plan.PostedBy,
            Reason = request.Reason.Trim(),
            CreatedBy = actorProvider.ActorId
        };

        try
        {
            await unitOfWork.LoanReversalRepository.CreateAsync(reversal, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>(LoanReversalRules.AlreadyRequested);
        }

        return AppResponses.Success("Reversal requested. Someone else must approve it.", reversal.Id);
    }
}
