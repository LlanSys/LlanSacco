using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.CheckOff.IntegrationEvents;
using LS.Application.Features.CheckOff.Ledger;
using LS.Application.Features.CheckOff.Services;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Reversals;

/// <summary>Approves a reversal. A payment is reversed at once; lines are reversed one by one after this, each with its own outcome.</summary>
public sealed record ApproveCheckoffReversalCommand(Guid ReversalId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ApproveCheckoffReversalCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    CheckoffReversalDecisions decisions,
    IContextEventPublisher<ICheckOffUnitOfWork> publisher,
    IPostedJournals postedJournals,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<ApproveCheckoffReversalCommand, AppResponse<bool>>
{
    // A retry reads everything again, so of two people deciding at once the second sees the first one's decision.
    public Task<AppResponse<bool>> Handle(ApproveCheckoffReversalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => DecideAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> DecideAsync(ApproveCheckoffReversalCommand command, CancellationToken cancellationToken)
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

        var now = clock.GetUtcNow();
        reversal.Approve(actor, now);

        if (payment is null)
        {
            await unitOfWork.CheckoffReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(new CheckoffReversalStarted(reversal.TenantId, reversal.Id, actor), cancellationToken).ConfigureAwait(false);
            return AppResponses.Success("Approved. The lines are being reversed.", true);
        }

        if (await EmployerJournals.FindReversalProblemAsync(payment, postedJournals, cancellationToken).ConfigureAwait(false) is { } refusal)
        {
            return AppResponses.Failure<bool>(refusal);
        }

        payment.ReversedAt = now;
        reversal.Complete(now);
        await unitOfWork.EmployerPaymentRepository.UpdateAsync(payment, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CheckoffReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(EmployerJournals.Reversed(payment, reversal, now), cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Payment reversed.", true);
    }
}
