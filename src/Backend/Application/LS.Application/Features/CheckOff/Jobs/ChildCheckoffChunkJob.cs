using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Shares.Commands;
using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Application.Features.Loans.LoanRepayments.Commands;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Jobs;

/// <summary>
/// Pays lines into the members' accounts. Each payment has a reference of its own, so posting a line again after an
/// interruption repeats nothing. A refused line keeps its reason and the others go on.
/// </summary>
public class ChildCheckoffChunkJob(ICheckOffUnitOfWork checkOffUnitOfWork,
    ICheckoffDepositTargets depositTargets, ILoanOwnershipQueries loanOwnership,
    IBackgroundRequestSender sender, ICurrentTenantProvider tenantProvider)
{
    private const int MaxReasonLength = 500;

    public async Task ExecuteAsync(Guid batchId, List<Guid> rowIds, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            throw new LS.Domain.Shared.Exceptions.TenantNotResolvedException();
        }

        foreach (var rowId in rowIds)
        {
            await checkOffUnitOfWork.ExecuteInTransactionAsync(() => ClaimRefusedAsync(tenantId, batchId, rowId, cancellationToken), cancellationToken);
            await checkOffUnitOfWork.ExecuteInTransactionAsync(() => PostAsync(tenantId, batchId, rowId, cancellationToken), cancellationToken);
        }
    }

    /// <summary>
    /// Clears the reason of an earlier refusal before paying again. Only a refused line can be left out, so from here on
    /// nobody can leave it out while its money is on the way.
    /// </summary>
    private async Task<bool> ClaimRefusedAsync(Guid tenantId, Guid batchId, Guid rowId, CancellationToken cancellationToken)
    {
        var row = await checkOffUnitOfWork.CheckoffStagingRowRepository.FirstOrDefaultAsync(
            r => r.Id == rowId && r.CheckoffBatchId == batchId && r.TenantId == tenantId
                && r.Status == CheckoffRowStatus.Validated && r.ExceptionReason != null,
            cancellationToken);

        if (row is not null)
        {
            row.ExceptionReason = null;
            await checkOffUnitOfWork.CheckoffStagingRowRepository.UpdateAsync(row, cancellationToken);
        }

        return true;
    }

    private async Task<bool> PostAsync(Guid tenantId, Guid batchId, Guid rowId, CancellationToken cancellationToken)
    {
        var row = await checkOffUnitOfWork.CheckoffStagingRowRepository.FirstOrDefaultAsync(
            r => r.Id == rowId && r.CheckoffBatchId == batchId && r.TenantId == tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Checkoff row was not found.");

        // Posted, or left out, since the list was read.
        if (row.Status is CheckoffRowStatus.Processed or CheckoffRowStatus.Failed)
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
            q => q.Where(a => a.TenantId == tenantId && a.CheckoffStagingRowId == rowId && a.Amount != 0).OrderBy(a => a.Id), cancellationToken);

        if (allocations.Any(a => a.Amount <= 0) || allocations.Sum(a => a.Amount) != row.AmountForLoans)
        {
            throw new InvalidOperationException("Checkoff loan allocations do not match the deduction.");
        }

        var (posted, refusal) = await PayAsync(tenantId, memberId, row, allocations, cancellationToken);
        row.PostedAmount = posted;
        row.Status = refusal is null ? CheckoffRowStatus.Processed : CheckoffRowStatus.Validated;
        row.ExceptionReason = refusal is { Length: > MaxReasonLength } ? refusal[..MaxReasonLength] : refusal;
        await checkOffUnitOfWork.CheckoffStagingRowRepository.UpdateAsync(row, cancellationToken);
        return true;
    }

    /// <summary>Loans go first: they are refused most often, and then nothing of the line has been posted yet.</summary>
    private async Task<(decimal Posted, string? Refusal)> PayAsync(
        Guid tenantId, Guid memberId, CheckoffStagingRow row, List<CheckoffStagingLoanAllocation> allocations, CancellationToken cancellationToken)
    {
        var posted = 0m;

        if (allocations.Count > 0)
        {
            var loanIds = allocations.Select(allocation => allocation.LoanId ?? Guid.Empty).Distinct().ToArray();

            if (!await loanOwnership.AllBelongToMemberAsync(tenantId, memberId, loanIds, cancellationToken))
            {
                return (posted, "A loan on this line does not belong to the member.");
            }
        }

        foreach (var allocation in allocations)
        {
            var repayment = await sender.SendAsync(
                new ProcessRepaymentCommand
                {
                    LoanApplicationId = allocation.LoanId ?? Guid.Empty,
                    Amount = allocation.Amount,
                    ReceiptNumber = $"{CheckoffPayments.ReferencePrefix}{allocation.Id:N}",
                    ReceivedFrom = CheckoffPayments.EmployerReceivable
                },
                cancellationToken);

            if (!repayment.IsSuccess)
            {
                return (posted, $"Loan {allocation.LoanNumber}: {ReasonOf(repayment)}");
            }

            posted += allocation.Amount;
        }

        if (row.AmountForShares > 0)
        {
            var reference = $"{CheckoffPayments.ReferencePrefix}{row.Id:N}:H";

            if (await FindProductAsync(() => depositTargets.ResolveShareProductAsync(tenantId, reference, cancellationToken)) is not { } productId)
            {
                return (posted, "Choose one share product for checkoff under Banking, Share Products.");
            }

            var purchase = await sender.SendAsync(
                new PurchaseSharesCommand(
                    memberId,
                    productId,
                    row.AmountForShares,
                    "Checkoff share payment",
                    reference,
                    CheckoffPayments.EmployerReceivable),
                cancellationToken);

            if (!purchase.IsSuccess)
            {
                return (posted, $"Shares: {ReasonOf(purchase)}");
            }

            posted += row.AmountForShares;
        }

        if (row.AmountForSavings > 0)
        {
            var reference = $"{CheckoffPayments.ReferencePrefix}{row.Id:N}:S";

            if (await FindProductAsync(() => depositTargets.ResolveSavingsProductAsync(tenantId, reference, cancellationToken)) is not { } productId)
            {
                return (posted, "Choose one savings product for checkoff under Banking, Savings Products.");
            }

            var deposit = await sender.SendAsync(
                new DepositSavingsCommand(
                    new DepositSavingsRequest(memberId, productId, row.AmountForSavings, "Checkoff savings payment", reference),
                    CheckoffPayments.EmployerReceivable),
                cancellationToken);

            if (!deposit.IsSuccess)
            {
                return (posted, $"Savings: {ReasonOf(deposit)}");
            }

            posted += row.AmountForSavings;
        }

        return (posted, null);
    }

    /// <summary>The contract throws when no single product is chosen for checkoff.</summary>
    private static async Task<Guid?> FindProductAsync(Func<Task<Guid>> resolve)
    {
        try
        {
            return await resolve();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string ReasonOf<T>(AppResponse<T> response) =>
        response.Error?.ValidationErrors?.Values.SelectMany(messages => messages).FirstOrDefault()
        ?? response.Error?.Message
        ?? "The payment was refused.";
}
