using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Banking.Reversals.Services;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Reversals.Commands;

/// <summary>
/// Approves a reversal and carries it out: the balances, the linked transaction and the request for the offsetting journal
/// commit together. The journal is dated today, also when the original's year is locked.
/// </summary>
/// <param name="TellerTillId">For cash at the counter, the open till it goes through; the original's till when empty.</param>
public sealed record ApproveBankingReversalCommand(Guid ReversalId, Guid? TellerTillId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ApproveBankingReversalCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ReversalPlanner planner,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IRequestHandler<ApproveBankingReversalCommand, AppResponse<bool>>
{
    // A retry reads everything again, so of two people deciding at once the second sees the first one's decision.
    public async Task<AppResponse<bool>> Handle(ApproveBankingReversalCommand command, CancellationToken cancellationToken)
    {
        try
        {
            return await unitOfWork.ExecuteInTransactionWithRetryAsync(
                () => ApproveAsync(command, cancellationToken),
                cancellationToken: cancellationToken,
                shouldCommit: response => response.IsSuccess)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            // Each transaction holds one linked reversal, whoever saves it first.
            return AppResponses.Conflict<bool>(BankingTransactionKinds.AlreadyReversed);
        }
    }

    private async Task<AppResponse<bool>> ApproveAsync(ApproveBankingReversalCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var reversal = await unitOfWork.BankingReversalRepository
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Id == command.ReversalId, cancellationToken)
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

        var now = clock.GetUtcNow();
        var planned = await planner
            .PlanAsync(
                new ReversalStep(reversal.Kind, reversal.TransactionId, tenantId, command.TellerTillId, IsApproval: true, now),
                cancellationToken)
            .ConfigureAwait(false);

        if (!planned.IsSuccess || planned.Data is not { } plan)
        {
            return AppResponses.Failure<bool>(planned.Error!);
        }

        var note = $"Reversal: {reversal.Reason}";
        await plan.ApplyAsync(note, actor, cancellationToken).ConfigureAwait(false);

        reversal.Decide(BankingReversalStatus.Approved, actor, now);
        await unitOfWork.BankingReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(
            JournalPostingRequestedIntegrationEvent.Reversal(
                tenantId,
                reversal.Id,
                plan.JournalReference,
                $"Reversal of {plan.JournalReference}: {reversal.Reason}",
                BankingLedgerSubjects.ModuleKey,
                now),
            cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success("Transaction reversed.", true);
    }
}
