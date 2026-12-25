using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.IntegrationEvents;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Batches;

/// <summary>Posts the lines of a batch that stopped partway. Lines already posted are never posted again.</summary>
public sealed record RetryCheckoffBatchCommand(Guid BatchId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RetryCheckoffBatchCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    IContextEventPublisher<ICheckOffUnitOfWork> publisher,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    TimeProvider clock) : IRequestHandler<RetryCheckoffBatchCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(RetryCheckoffBatchCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => RetryAsync(command.BatchId, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> RetryAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var batch = await unitOfWork.CheckoffBatchRepository
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == batchId, cancellationToken)
            .ConfigureAwait(false);

        if (batch is null)
        {
            return AppResponses.NotFound<bool>("Batch not found.");
        }

        if (batch.WasPreparedBy(actorProvider.ActorId))
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("The batch requires an independent officer to post it."));
        }

        var hasRefusedLines = await unitOfWork.CheckoffStagingRowRepository
            .AnyAsync(CheckoffPostingRules.IsRefused(tenantId, batch.Id), cancellationToken)
            .ConfigureAwait(false);

        if (!CheckoffPostingRules.CanRetry(batch, hasRefusedLines, clock.GetUtcNow()))
        {
            return AppResponses.Conflict<bool>("This batch is not waiting to be posted again.");
        }

        batch.StartPosting(actorProvider.ActorId);
        await unitOfWork.CheckoffBatchRepository.UpdateAsync(batch, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(new CheckoffPostingRequested(tenantId, batch.Id, actorProvider.ActorId), cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Posting started again.", true);
    }
}
