using LS.Application.Features.Banking.Reversals.Contracts.Interfaces;
using LS.Application.Features.Banking.Shares;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Features.Banking.Shares.Enums;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Banking.Reversals.Services;

/// <summary>
/// Takes back shares bought in error, at the price paid. The member is left with at least the product's minimum, or with
/// none: a purchase recorded for the wrong member leaves nothing behind.
/// </summary>
internal sealed class ShareReverser(IBankingUnitOfWork unitOfWork, InterestDates dates) : ITransactionReverser
{
    public bool Reverses(BankingTransactionKind kind) => kind == BankingTransactionKind.SharePurchase;

    public async Task<ReversalPlan?> PlanAsync(ReversalStep step, CancellationToken cancellationToken)
    {
        var purchase = await unitOfWork.ShareTransactionRepository
            .FirstOrDefaultAsync(t => t.Id == step.TransactionId && t.TransactionType == ShareTransactionType.Purchase, cancellationToken)
            .ConfigureAwait(false);

        if (purchase is null)
        {
            return null;
        }

        var account = await unitOfWork.ShareAccountRepository
            .FirstOrDefaultAsync(a => a.Id == purchase.ShareAccountId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The share transaction has no account.");

        return new ReversalPlan
        {
            Transaction = purchase,
            JournalReference = ShareJournals.Reference(purchase),
            PaymentReference = purchase.ReferenceNumber,
            MemberId = account.MemberId,
            Amount = purchase.TotalAmount,
            RecordedAt = purchase.CreatedAt,
            PostedBy = purchase.CreatedBy,
            Problem = await FindProblemAsync(purchase, account, cancellationToken).ConfigureAwait(false),
            ApplyAsync = (note, actor, token) => ApplyAsync(purchase, account, step.Now, note, actor, token)
        };
    }

    private async Task<AppError?> FindProblemAsync(ShareTransaction purchase, ShareAccount account, CancellationToken cancellationToken)
    {
        var transferred = await unitOfWork.ShareTransactionRepository
            .AnyAsync(
                t => t.ShareAccountId == account.Id && t.TransactionType == ShareTransactionType.TransferOut && t.CreatedAt > purchase.CreatedAt,
                cancellationToken)
            .ConfigureAwait(false);

        var product = await unitOfWork.ShareProductRepository
            .FirstOrDefaultAsync(p => p.Id == account.ShareProductId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The share account has no product.");

        return FindProblem(purchase, account, product.MinimumShares, transferred);
    }

    /// <param name="hasTransferred">Shares left the account after this purchase.</param>
    internal static AppError? FindProblem(ShareTransaction purchase, ShareAccount account, int minimumShares, bool hasTransferred)
    {
        var left = account.TotalShares - purchase.NumberOfShares;

        if (hasTransferred || left < 0)
        {
            return AppError.BusinessRule("The member has transferred shares since this purchase. Transfer them back first.");
        }

        return left > 0 && left < minimumShares
            ? AppError.BusinessRule($"The member would keep {left} shares, below the minimum of {minimumShares}.")
            : null;
    }

    private async Task ApplyAsync(
        ShareTransaction purchase, ShareAccount account, DateTimeOffset now, string note, string actor, CancellationToken cancellationToken)
    {
        var transactionDate = await dates.ForSharesAsync(purchase.TransactionDate, now, cancellationToken).ConfigureAwait(false);

        account.RemoveShares(purchase.NumberOfShares, purchase.PricePerShare, actor);
        purchase.ReversedAt = now;
        await unitOfWork.ShareAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        await unitOfWork.ShareTransactionRepository.UpdateAsync(purchase, cancellationToken).ConfigureAwait(false);
        await unitOfWork.ShareTransactionRepository
            .CreateAsync(ShareTransaction.ReversePurchase(purchase, transactionDate, note, actor), cancellationToken)
            .ConfigureAwait(false);
    }
}
