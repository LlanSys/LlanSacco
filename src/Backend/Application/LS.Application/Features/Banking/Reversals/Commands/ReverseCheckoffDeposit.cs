using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Banking.Reversals.Services;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Shares.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Reversals.Commands;

/// <summary>
/// Takes back the savings or shares that checkoff paid for. CheckOff sends it once a reversal is approved there; no endpoint
/// does. Sending it again changes nothing more.
/// </summary>
/// <param name="Reference">The payment reference checkoff gave.</param>
public sealed record ReverseCheckoffDepositCommand(string Reference, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ReverseCheckoffDepositCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ReversalPlanner planner,
    ReversalCompletion completion,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IRequestHandler<ReverseCheckoffDepositCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ReverseCheckoffDepositCommand command, CancellationToken cancellationToken)
    {
        try
        {
            return await unitOfWork.ExecuteInTransactionWithRetryAsync(
                () => ReverseAsync(command, cancellationToken),
                cancellationToken: cancellationToken,
                shouldCommit: response => response.IsSuccess)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            // Each transaction holds one linked reversal, so another delivery of the same request has just saved it.
            return Done();
        }
    }

    private async Task<AppResponse<bool>> ReverseAsync(ReverseCheckoffDepositCommand command, CancellationToken cancellationToken)
    {
        if (!CheckoffPayments.IsCheckoff(command.Reference)
            || await FindAsync(command.Reference, cancellationToken).ConfigureAwait(false) is not var (kind, id, isReversed))
        {
            return AppResponses.NotFound<bool>("Payment not found.");
        }

        if (isReversed)
        {
            return Done();
        }

        var now = clock.GetUtcNow();
        var planned = await planner
            .PlanAsync(
                new ReversalStep(kind, id, tenantProvider.TenantId, null, IsApproval: true, now, IsForCheckoff: true),
                cancellationToken)
            .ConfigureAwait(false);

        if (!planned.IsSuccess || planned.Data is not { } plan)
        {
            return AppResponses.Failure<bool>(planned.Error!);
        }

        await completion.CarryOutAsync(plan, id, command.Reason, actorProvider.ActorId, now, cancellationToken).ConfigureAwait(false);
        return Done();
    }

    private async Task<(BankingTransactionKind Kind, Guid Id, bool IsReversed)?> FindAsync(string reference, CancellationToken cancellationToken)
    {
        var deposit = await unitOfWork.SavingsTransactionRepository
            .FirstOrDefaultAsync(t => t.ExternalReferenceId == reference && t.Type == SavingsTransactionType.Deposit, cancellationToken)
            .ConfigureAwait(false);

        if (deposit is not null)
        {
            return (BankingTransactionKind.SavingsDeposit, deposit.Id, deposit.ReversedAt is not null);
        }

        var purchase = await unitOfWork.ShareTransactionRepository
            .FirstOrDefaultAsync(t => t.ReferenceNumber == reference && t.TransactionType == ShareTransactionType.Purchase, cancellationToken)
            .ConfigureAwait(false);

        return purchase is null ? null : (BankingTransactionKind.SharePurchase, purchase.Id, purchase.ReversedAt is not null);
    }

    private static AppResponse<bool> Done() => AppResponses.Success("Payment reversed.", true);
}
