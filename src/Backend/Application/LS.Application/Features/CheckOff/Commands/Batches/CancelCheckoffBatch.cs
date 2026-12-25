using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Batches;

/// <summary>Gives up a batch that was never posted. Its reference can be used again.</summary>
public sealed record CancelCheckoffBatchCommand(Guid BatchId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class CancelCheckoffBatchCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<CancelCheckoffBatchCommand, AppResponse<bool>>
{
    private const string TooLate = "This batch can no longer be cancelled.";

    public async Task<AppResponse<bool>> Handle(CancelCheckoffBatchCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var batch = await unitOfWork.CheckoffBatchRepository
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == command.BatchId, cancellationToken)
            .ConfigureAwait(false);

        if (batch is null)
        {
            return AppResponses.NotFound<bool>("Batch not found.");
        }

        if (!batch.CanBeCancelled)
        {
            return AppResponses.Conflict<bool>(TooLate);
        }

        batch.Status = CheckoffBatchStatus.Cancelled;

        try
        {
            await unitOfWork.CheckoffBatchRepository.UpdateAsync(batch, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<bool>(TooLate);
        }

        return AppResponses.Success("Batch cancelled.", true);
    }
}
