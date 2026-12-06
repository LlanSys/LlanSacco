using LS.Application.Features.Cutover.OpeningBalances.Services;
using LS.Domain.Features.Cutover.Contracts;
using LS.Domain.Features.Cutover.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Cutover.OpeningBalances.Commands;

/// <summary>
/// The checker's approval of the exact dry-run result. It requires a clean dry run, an approver other than the
/// preparer, rows unchanged since the dry run (content hash), and no other opened book for the tenant.
/// </summary>
public sealed record ApproveOpeningBalanceBatchCommand(Guid BatchId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ApproveOpeningBalanceBatchCommandHandler(
    ICutoverUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider)
    : IRequestHandler<ApproveOpeningBalanceBatchCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ApproveOpeningBalanceBatchCommand command, CancellationToken cancellationToken)
    {
        var batch = await unitOfWork.OpeningBalanceBatchRepository.FindByIdAsync(command.BatchId, cancellationToken).ConfigureAwait(false);
        if (batch is null)
        {
            return AppResponses.NotFound<bool>("Opening-balance batch not found.");
        }

        if (batch.Status != OpeningBalanceBatchStatus.Validated)
        {
            return AppResponses.Conflict<bool>("Only a validated batch can be approved. Run the dry run first.");
        }

        if (batch.ExceptionCount > 0 || batch.ControlDifferenceCount > 0)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule(
                "The dry run has row exceptions or control differences. Correct the source book and stage a new batch."));
        }

        var actor = actorProvider.ActorId;
        if (string.Equals(actor, batch.PreparedBy, StringComparison.Ordinal))
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("An independent approver is required; the preparer cannot approve the batch."));
        }

        var rows = await unitOfWork.OpeningBalanceRowRepository
            .ListAsync(q => q.Where(r => r.BatchId == batch.Id), cancellationToken).ConfigureAwait(false);
        if (!string.Equals(OpeningBalanceContentHash.Compute(batch, rows), batch.ContentHash, StringComparison.Ordinal))
        {
            return AppResponses.Conflict<bool>("The batch changed after its dry run. Run the dry run again before approval.");
        }

        var opened = await unitOfWork.OpeningBalanceBatchRepository.FirstOrDefaultAsync(
            b => b.TenantId == batch.TenantId && b.Id != batch.Id && UploadOpeningBalanceBatchCommandHandler.BookOpened.Contains(b.Status),
            cancellationToken).ConfigureAwait(false);
        if (opened is not null)
        {
            return AppResponses.Conflict<bool>("Another opening-balance batch is already approved or posted for this tenant.");
        }

        batch.Status = OpeningBalanceBatchStatus.Approved;
        batch.ApprovedBy = actor;
        batch.ApprovedAt = DateTimeOffset.UtcNow;
        await unitOfWork.OpeningBalanceBatchRepository.UpdateAsync(batch, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Opening-balance batch approved.", true);
    }
}
