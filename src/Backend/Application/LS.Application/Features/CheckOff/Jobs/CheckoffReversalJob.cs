using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Commands.Reversals;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;

namespace LS.Application.Features.CheckOff.Jobs;

/// <summary>Carries out an approved reversal, line by line. Running it again only finishes what is left.</summary>
public sealed class CheckoffReversalJob(ICheckOffUnitOfWork unitOfWork, IBackgroundRequestSender sender, TimeProvider clock)
{
    public async Task ExecuteAsync(Guid reversalId, CancellationToken cancellationToken)
    {
        if (!await unitOfWork.CheckoffReversalRepository
            .AnyAsync(r => r.Id == reversalId && r.Status == CheckoffReversalStatus.Reversing, cancellationToken)
            .ConfigureAwait(false))
        {
            return;
        }

        var lineIds = await unitOfWork.CheckoffReversalLineRepository
            .ListAsync(
                q => q.Where(l => l.CheckoffReversalId == reversalId
                    && (l.Status == CheckoffReversalLineStatus.Requested || l.Status == CheckoffReversalLineStatus.WaitingForBanking))
                    .OrderBy(l => l.Id)
                    .Select(l => l.Id),
                cancellationToken)
            .ConfigureAwait(false);

        foreach (var lineId in lineIds)
        {
            await sender.SendAsync(new ReverseCheckoffLineCommand(lineId), cancellationToken).ConfigureAwait(false);
        }

        await FinishAsync(reversalId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Banking answered about a loan part, so the line that waited for it goes on or ends.</summary>
    /// <param name="refusal">Why the loan part stands, or null when it is reversed.</param>
    public async Task ResumeAsync(string receiptNumber, string? refusal, CancellationToken cancellationToken)
    {
        if (CheckoffReferences.FindLoanAllocation(receiptNumber) is not { } allocationId)
        {
            return;
        }

        var allocation = await unitOfWork.CheckoffStagingLoanAllocationRepository
            .FirstOrDefaultAsync(q => q.Where(a => a.Id == allocationId).Select(a => new { a.CheckoffStagingRowId, a.LoanNumber }), cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The loan part was not found.");

        var line = await unitOfWork.CheckoffReversalLineRepository
            .FirstOrDefaultAsync(
                l => l.CheckoffStagingRowId == allocation.CheckoffStagingRowId
                    && (l.Status == CheckoffReversalLineStatus.Requested || l.Status == CheckoffReversalLineStatus.WaitingForBanking),
                cancellationToken)
            .ConfigureAwait(false);

        if (line is null)
        {
            return;
        }

        var problem = refusal is null ? null : $"Loan {allocation.LoanNumber}: {refusal}";
        await sender.SendAsync(new ReverseCheckoffLineCommand(line.Id, problem), cancellationToken).ConfigureAwait(false);
        await FinishAsync(line.CheckoffReversalId, cancellationToken).ConfigureAwait(false);
    }

    private Task<bool> FinishAsync(Guid reversalId, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var reversal = await unitOfWork.CheckoffReversalRepository
                    .FirstOrDefaultAsync(r => r.Id == reversalId, cancellationToken)
                    .ConfigureAwait(false);

                if (reversal?.Status != CheckoffReversalStatus.Reversing
                    || await unitOfWork.CheckoffReversalLineRepository
                        .AnyAsync(
                            l => l.CheckoffReversalId == reversalId
                                && (l.Status == CheckoffReversalLineStatus.Requested || l.Status == CheckoffReversalLineStatus.WaitingForBanking),
                            cancellationToken)
                        .ConfigureAwait(false))
                {
                    return false;
                }

                reversal.Complete(clock.GetUtcNow());
                await unitOfWork.CheckoffReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
                return true;
            },
            cancellationToken: cancellationToken);
}
