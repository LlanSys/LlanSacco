using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Shares.Commands;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Application.Features.Loans.LoanRepayments.Commands;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Features.Banking.Savings.Dtos;

namespace LS.Application.Features.CheckOff.Jobs;

public class ChildCheckoffChunkJob(ICheckOffUnitOfWork checkOffUnitOfWork,
    ICheckoffDepositTargets depositTargets, ILoanOwnershipQueries loanOwnership,
    IBackgroundRequestSender sender, ICurrentTenantProvider tenantProvider)
{
    public async Task ExecuteAsync(Guid batchId, List<Guid> rowIds, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            throw new LS.Domain.Shared.Exceptions.TenantNotResolvedException();
        }

        foreach (var rowId in rowIds)
        {
            await checkOffUnitOfWork.ExecuteInTransactionAsync(
                async () =>
                {
                    var row = await checkOffUnitOfWork.CheckoffStagingRowRepository.FirstOrDefaultAsync(
                        r => r.Id == rowId && r.CheckoffBatchId == batchId && r.TenantId == tenantId, cancellationToken)
                        ?? throw new InvalidOperationException("Checkoff row was not found.");

                    if (row.Status == CheckoffRowStatus.Processed)
                    {
                        return true;
                    }

                    if (row.Status != CheckoffRowStatus.Validated || row.ResolvedMemberId is not Guid memberId || memberId == Guid.Empty)
                    {
                        throw new InvalidOperationException("Checkoff row is not validated.");
                    }

                    if (row.AmountForSavings < 0 || row.AmountForShares < 0 || row.AmountForLoans < 0 || row.TotalDeducted <= 0 ||
                        row.TotalDeducted != row.AmountForSavings + row.AmountForShares + row.AmountForLoans)
                    {
                        throw new InvalidOperationException("Checkoff row amounts are inconsistent.");
                    }

                    var allocations = await checkOffUnitOfWork.CheckoffStagingLoanAllocationRepository.ListAsync(
                        q => q.Where(a => a.TenantId == tenantId && a.CheckoffStagingRowId == rowId), cancellationToken);

                    if (allocations.Any(a => a.Amount <= 0) || allocations.Sum(a => a.Amount) != row.AmountForLoans)
                    {
                        throw new InvalidOperationException("Checkoff loan allocations do not match the deduction.");
                    }

                    if (allocations.Count > 0)
                    {
                        var loanIds = allocations.Select(allocation => allocation.LoanId).Distinct().ToArray();

                        if (!await loanOwnership.AllBelongToMemberAsync(tenantId, memberId, loanIds, cancellationToken).ConfigureAwait(false))
                        {
                            throw new InvalidOperationException("Checkoff loan does not belong to the resolved member.");
                        }
                    }

                    if (row.AmountForSavings > 0)
                    {
                        var reference = $"CHK:{row.Id:N}:S";
                        var productId = await depositTargets.ResolveSavingsProductAsync(tenantId, reference, cancellationToken).ConfigureAwait(false);
                        var result = await sender.SendAsync(
                        new DepositSavingsCommand(new DepositSavingsRequest(
                            memberId, productId, row.AmountForSavings, "Checkoff savings payment", reference)),
                        cancellationToken);

                        if (!result.IsSuccess)
                        {
                            throw new InvalidOperationException("Checkoff savings payment was rejected.");
                        }
                    }

                    if (row.AmountForShares > 0)
                    {
                        var reference = $"CHK:{row.Id:N}:H";
                        var productId = await depositTargets.ResolveShareProductAsync(tenantId, reference, cancellationToken).ConfigureAwait(false);
                        var result = await sender.SendAsync(
                        new PurchaseSharesCommand(
                        memberId,
                        productId,
                            row.AmountForShares,
                        "Checkoff share payment",
                        reference),
                        cancellationToken);

                        if (!result.IsSuccess)
                        {
                            throw new InvalidOperationException("Checkoff share payment was rejected.");
                        }
                    }

                    foreach (var allocation in allocations)
                    {
                        var result = await sender.SendAsync(new ProcessRepaymentCommand
                        {
                            LoanApplicationId = allocation.LoanId,
                            Amount = allocation.Amount,
                            ReceiptNumber = $"CHK:{allocation.Id:N}"
                        }, cancellationToken);

                        if (!result.IsSuccess)
                        {
                            throw new InvalidOperationException("Checkoff loan payment was rejected.");
                        }
                    }
                    row.Status = CheckoffRowStatus.Processed;
                    row.ExceptionReason = null;
                    await checkOffUnitOfWork.CheckoffStagingRowRepository.UpdateAsync(row, cancellationToken);
                    return true;
                },
                cancellationToken);
        }
    }
}
