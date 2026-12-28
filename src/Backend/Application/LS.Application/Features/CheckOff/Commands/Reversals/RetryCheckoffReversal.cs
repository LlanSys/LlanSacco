using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.IntegrationEvents;
using LS.Application.Features.CheckOff.Services;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Reversals;

/// <summary>Tries the rest of an approved reversal again: lines that are partly reversed, or that it never reached.</summary>
public sealed record RetryCheckoffReversalCommand(Guid ReversalId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RetryCheckoffReversalCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    CheckoffReversalDecisions decisions,
    IContextEventPublisher<ICheckOffUnitOfWork> publisher,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<RetryCheckoffReversalCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(RetryCheckoffReversalCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => DecideAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> DecideAsync(RetryCheckoffReversalCommand command, CancellationToken cancellationToken)
    {
        if (await decisions.FindAsync(command.ReversalId, cancellationToken).ConfigureAwait(false) is not var (reversal, batch, payment))
        {
            return AppResponses.NotFound<bool>("Reversal request not found.");
        }

        var actor = actorProvider.ActorId;

        if (CheckoffReversalRules.WhyNotIndependent(reversal, batch, payment, actor) is { } problem)
        {
            return AppResponses.Failure<bool>(problem);
        }

        var partlyReversed = await unitOfWork.CheckoffReversalLineRepository
            .ListAsync(
                q => q.Where(l => l.CheckoffReversalId == reversal.Id && l.Status == CheckoffReversalLineStatus.PartlyReversed),
                cancellationToken)
            .ConfigureAwait(false);

        var now = clock.GetUtcNow();

        if (!CheckoffReversalRules.CanRetry(reversal, partlyReversed.Count > 0, now))
        {
            return AppResponses.Conflict<bool>("This reversal is not waiting to be tried again.");
        }

        foreach (var line in partlyReversed)
        {
            line.Restart();
            await unitOfWork.CheckoffReversalLineRepository.UpdateAsync(line, cancellationToken).ConfigureAwait(false);
        }

        reversal.Restart(now);
        await unitOfWork.CheckoffReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(new CheckoffReversalStarted(reversal.TenantId, reversal.Id, actor), cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("The reversal started again.", true);
    }
}
