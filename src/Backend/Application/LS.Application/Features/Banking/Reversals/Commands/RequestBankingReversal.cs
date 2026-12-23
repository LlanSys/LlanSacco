using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Banking.Reversals.Services;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Reversals.Entities;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Reversals.Commands;

/// <summary>Asks for a transaction to be reversed. Nothing changes until someone else approves it.</summary>
public sealed record RequestBankingReversalCommand(RequestBankingReversalRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RequestBankingReversalCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ReversalPlanner planner,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IRequestHandler<RequestBankingReversalCommand, AppResponse<Guid>>
{
    private const string AlreadyRequested = "A reversal of this transaction is already waiting for approval.";

    public async Task<AppResponse<Guid>> Handle(RequestBankingReversalCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var request = command.Request;
        var kind = request.Kind.ToEnum<BankingTransactionKind>();
        var planned = await planner
            .PlanAsync(new ReversalStep(kind, request.TransactionId, tenantId, null, IsApproval: false, clock.GetUtcNow()), cancellationToken)
            .ConfigureAwait(false);

        if (!planned.IsSuccess || planned.Data is not { } plan)
        {
            return AppResponses.Failure<Guid>(planned.Error!);
        }

        if (await unitOfWork.BankingReversalRepository
            .AnyAsync(r => r.TransactionId == request.TransactionId && r.Status == BankingReversalStatus.Pending, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>(AlreadyRequested);
        }

        var reversal = new BankingReversal
        {
            TenantId = tenantId,
            Kind = kind,
            TransactionId = request.TransactionId,
            JournalReference = plan.JournalReference,
            MemberId = plan.MemberId,
            Amount = plan.Amount,
            TransactionAt = plan.RecordedAt,
            PostedBy = plan.PostedBy,
            TellerTillId = plan.TellerTillId,
            Reason = request.Reason.Trim(),
            CreatedBy = actorProvider.ActorId
        };

        try
        {
            await unitOfWork.BankingReversalRepository.CreateAsync(reversal, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>(AlreadyRequested);
        }

        return AppResponses.Success("Reversal requested. Someone else must approve it.", reversal.Id);
    }
}
