using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Services;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Batches;

/// <summary>
/// Ends a refused line that will never post, for example because the loan was repaid meanwhile, so the batch can finish.
/// A part that did post stays posted.
/// </summary>
public sealed record LeaveOutCheckoffLineCommand(Guid BatchId, Guid RowId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class LeaveOutCheckoffLineCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IRequestHandler<LeaveOutCheckoffLineCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(LeaveOutCheckoffLineCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => LeaveOutAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> LeaveOutAsync(LeaveOutCheckoffLineCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var batch = await unitOfWork.CheckoffBatchRepository
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == command.BatchId, cancellationToken)
            .ConfigureAwait(false);

        var row = await unitOfWork.CheckoffStagingRowRepository
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Id == command.RowId && r.CheckoffBatchId == command.BatchId, cancellationToken)
            .ConfigureAwait(false);

        if (batch is null || row is null)
        {
            return AppResponses.NotFound<bool>("Line not found.");
        }

        if (batch.WasPreparedBy(actorProvider.ActorId))
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("The batch requires an independent officer to post it."));
        }

        if (batch.Status != CheckoffBatchStatus.Posting || row.Status != CheckoffRowStatus.Validated || row.ExceptionReason is null)
        {
            return AppResponses.Conflict<bool>("Only a refused line can be left out.");
        }

        await CheckoffLineEnding.EndAsync(unitOfWork, batch, row, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Line left out.", true);
    }
}
