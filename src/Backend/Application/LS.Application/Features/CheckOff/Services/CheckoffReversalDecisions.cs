using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.CheckOff.Services;

/// <summary>What the commands that decide a request share.</summary>
internal sealed class CheckoffReversalDecisions(ICheckOffUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider)
{
    /// <summary>The request with the batch or the payment it is about, or null when there is none.</summary>
    public async Task<(CheckoffReversal Reversal, CheckoffBatch? Batch, EmployerPayment? Payment)?> FindAsync(
        Guid reversalId, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var reversal = await unitOfWork.CheckoffReversalRepository
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Id == reversalId, cancellationToken)
            .ConfigureAwait(false);

        if (reversal is null)
        {
            return null;
        }

        var batch = reversal.CheckoffBatchId is { } batchId
            ? await unitOfWork.CheckoffBatchRepository.FirstOrDefaultAsync(b => b.Id == batchId, cancellationToken).ConfigureAwait(false)
            : null;

        var payment = reversal.EmployerPaymentId is { } paymentId
            ? await unitOfWork.EmployerPaymentRepository.FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken).ConfigureAwait(false)
            : null;

        return batch is null && payment is null
            ? throw new InvalidOperationException("The reversal has neither a batch nor a payment.")
            : (reversal, batch, payment);
    }

    /// <summary>Saves a rejection or withdrawal, after which its lines can be asked for again.</summary>
    public async Task DropAsync(CheckoffReversal reversal, CancellationToken cancellationToken)
    {
        await unitOfWork.CheckoffReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);

        foreach (var line in await unitOfWork.CheckoffReversalLineRepository
            .ListAsync(q => q.Where(l => l.CheckoffReversalId == reversal.Id && l.Status == CheckoffReversalLineStatus.Requested), cancellationToken)
            .ConfigureAwait(false))
        {
            line.Drop();
            await unitOfWork.CheckoffReversalLineRepository.UpdateAsync(line, cancellationToken).ConfigureAwait(false);
        }
    }
}
