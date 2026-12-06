using LS.Domain.Features.Cutover.Contracts;
using LS.Domain.Features.Cutover.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Cutover.OpeningBalances.Commands;

/// <summary>Rejects a batch before posting, with a reason. A corrected batch is staged as a new batch.</summary>
public sealed record RejectOpeningBalanceBatchCommand(Guid BatchId, string Reason) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RejectOpeningBalanceBatchCommandHandler(
    ICutoverUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider)
    : IRequestHandler<RejectOpeningBalanceBatchCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(RejectOpeningBalanceBatchCommand command, CancellationToken cancellationToken)
    {
        var batch = await unitOfWork.OpeningBalanceBatchRepository.FindByIdAsync(command.BatchId, cancellationToken).ConfigureAwait(false);
        if (batch is null)
        {
            return AppResponses.NotFound<bool>("Opening-balance batch not found.");
        }

        if (batch.Status is not (OpeningBalanceBatchStatus.Staged or OpeningBalanceBatchStatus.Validated or OpeningBalanceBatchStatus.Approved))
        {
            return AppResponses.Conflict<bool>($"A {batch.Status} batch can no longer be rejected.");
        }

        batch.Status = OpeningBalanceBatchStatus.Rejected;
        batch.RejectedBy = actorProvider.ActorId;
        batch.RejectionReason = command.Reason.Trim();
        await unitOfWork.OpeningBalanceBatchRepository.UpdateAsync(batch, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Opening-balance batch rejected.", true);
    }
}
