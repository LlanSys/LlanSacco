using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.CheckOff.Jobs;

public class MasterCheckoffBatchJob(ICheckOffUnitOfWork unitOfWork,
    ChildCheckoffChunkJob childJob, ICurrentTenantProvider tenantProvider)
{
    public async Task ExecuteAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            throw new LS.Domain.Shared.Exceptions.TenantNotResolvedException();
        }

        var batch = await unitOfWork.CheckoffBatchRepository.FirstOrDefaultAsync(b => b.Id == batchId && b.TenantId == tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Checkoff batch was not found.");

        if (batch.Status == CheckoffBatchStatus.Posted)
        {
            return;
        }

        if (batch.Status != CheckoffBatchStatus.Posting)
        {
            throw new InvalidOperationException("Checkoff batch is not ready for posting.");
        }

        var last = Guid.Empty;

        // By ID, because a refused line stays validated and would be found again.
        while (true)
        {
            var ids = await unitOfWork.CheckoffStagingRowRepository.ListAsync(
                q => q
                    .Where(r => r.TenantId == tenantId && r.CheckoffBatchId == batchId && r.Status == CheckoffRowStatus.Validated
                        && r.Id.CompareTo(last) > 0)
                    .OrderBy(r => r.Id)
                    .Take(100)
                    .Select(r => r.Id),
                cancellationToken);

            if (ids.Count == 0)
            {
                break;
            }

            await childJob.ExecuteAsync(batchId, ids.ToList(), cancellationToken);
            last = ids[^1];
        }
        var incomplete = await unitOfWork.CheckoffStagingRowRepository.ListAsync(
            q => q
                .Where(r => r.TenantId == tenantId && r.CheckoffBatchId == batchId && r.Status != CheckoffRowStatus.Processed
                    && r.Status != CheckoffRowStatus.Failed)
                .Take(1)
                .Select(r => r.Id),
            cancellationToken);

        if (incomplete.Count != 0)
        {
            throw new InvalidOperationException("Checkoff batch contains unprocessed rows.");
        }

        batch.FinishPosting();
        await unitOfWork.CheckoffBatchRepository.UpdateAsync(batch, cancellationToken);
        await unitOfWork.CompleteAsync(cancellationToken);
    }
}
