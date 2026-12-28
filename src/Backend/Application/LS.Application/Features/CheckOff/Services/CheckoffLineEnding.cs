using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;

namespace LS.Application.Features.CheckOff.Services;

internal static class CheckoffLineEnding
{
    /// <summary>
    /// Ends a refused line, so it is never posted again. The batch is finished when it was the last one waiting. The caller
    /// has a transaction open.
    /// </summary>
    public static async Task EndAsync(
        ICheckOffUnitOfWork unitOfWork, CheckoffBatch batch, CheckoffStagingRow row, CancellationToken cancellationToken)
    {
        row.Status = CheckoffRowStatus.Failed;
        await unitOfWork.CheckoffStagingRowRepository.UpdateAsync(row, cancellationToken).ConfigureAwait(false);

        // Saved with the batch even when it does not finish, so of two people ending the last lines one sees the other's.
        if (!await unitOfWork.CheckoffStagingRowRepository
            .AnyAsync(
                r => r.TenantId == batch.TenantId && r.CheckoffBatchId == batch.Id && r.Id != row.Id && r.Status == CheckoffRowStatus.Validated,
                cancellationToken)
            .ConfigureAwait(false))
        {
            batch.FinishPosting();
        }

        await unitOfWork.CheckoffBatchRepository.UpdateAsync(batch, cancellationToken).ConfigureAwait(false);
    }
}
