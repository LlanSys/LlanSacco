using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Banking.Savings;
using LS.Application.Features.Banking.Shares;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Shares.Enums;

namespace LS.Application.Features.Banking.Reversals.Services;

/// <summary>The checks of <see cref="ReversalPlanner"/> for a whole batch at once.</summary>
internal sealed class CheckoffDepositReversals(IBankingUnitOfWork unitOfWork, IPostedJournals postedJournals) : ICheckoffDepositReversals
{
    public async Task<IReadOnlyDictionary<string, CheckoffPaymentCheck>> CheckAsync(
        IReadOnlyCollection<string> references, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(references);
        var checks = new Dictionary<string, CheckoffPaymentCheck>(StringComparer.Ordinal);

        foreach (var chunk in references.Where(CheckoffPayments.IsCheckoff).Distinct(StringComparer.Ordinal).Chunk(500))
        {
            await CheckSavingsAsync(chunk, checks, cancellationToken).ConfigureAwait(false);
            await CheckSharesAsync(chunk, checks, cancellationToken).ConfigureAwait(false);
        }

        return checks;
    }

    private async Task CheckSavingsAsync(string[] references, Dictionary<string, CheckoffPaymentCheck> checks, CancellationToken cancellationToken)
    {
        var deposits = await unitOfWork.SavingsTransactionRepository
            .ListAsync(
                q => q.Where(t => t.Type == SavingsTransactionType.Deposit && t.ExternalReferenceId != null
                    && references.Contains(t.ExternalReferenceId)),
                cancellationToken)
            .ConfigureAwait(false);

        if (deposits.Count == 0)
        {
            return;
        }

        var accountIds = deposits.Select(deposit => deposit.SavingsAccountId).Distinct().ToArray();
        var accounts = (await unitOfWork.SavingsAccountRepository
            .ListAsync(q => q.Where(a => accountIds.Contains(a.Id)), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(account => account.Id);

        var posted = await postedJournals.FindAsync([.. deposits.Select(SavingsJournals.Reference)], cancellationToken).ConfigureAwait(false);

        foreach (var deposit in deposits)
        {
            checks[deposit.ExternalReferenceId!] = Check(
                deposit.Amount,
                deposit.ReversedAt is not null,
                posted.Contains(SavingsJournals.Reference(deposit)),
                () => SavingsReverser.FindProblem(accounts[deposit.SavingsAccountId], deposit)?.Message);
        }
    }

    private async Task CheckSharesAsync(string[] references, Dictionary<string, CheckoffPaymentCheck> checks, CancellationToken cancellationToken)
    {
        var purchases = await unitOfWork.ShareTransactionRepository
            .ListAsync(
                q => q.Where(t => t.TransactionType == ShareTransactionType.Purchase && t.ReferenceNumber != null
                    && references.Contains(t.ReferenceNumber)),
                cancellationToken)
            .ConfigureAwait(false);

        if (purchases.Count == 0)
        {
            return;
        }

        var accountIds = purchases.Select(purchase => purchase.ShareAccountId).Distinct().ToArray();
        var accounts = (await unitOfWork.ShareAccountRepository
            .ListAsync(q => q.Where(a => accountIds.Contains(a.Id)), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(account => account.Id);

        var productIds = accounts.Values.Select(account => account.ShareProductId).Distinct().ToArray();
        var minimums = (await unitOfWork.ShareProductRepository
            .ListAsync(q => q.Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.MinimumShares }), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(product => product.Id, product => product.MinimumShares);

        var transfers = (await unitOfWork.ShareTransactionRepository
            .ListAsync(
                q => q.Where(t => accountIds.Contains(t.ShareAccountId) && t.TransactionType == ShareTransactionType.TransferOut)
                    .GroupBy(t => t.ShareAccountId)
                    .Select(group => new { AccountId = group.Key, Last = group.Max(t => t.CreatedAt) }),
                cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(transfer => transfer.AccountId, transfer => transfer.Last);

        var posted = await postedJournals.FindAsync([.. purchases.Select(ShareJournals.Reference)], cancellationToken).ConfigureAwait(false);

        foreach (var purchase in purchases)
        {
            var account = accounts[purchase.ShareAccountId];
            var hasTransferred = transfers.TryGetValue(account.Id, out var last) && last > purchase.CreatedAt;
            checks[purchase.ReferenceNumber!] = Check(
                purchase.TotalAmount,
                purchase.ReversedAt is not null,
                posted.Contains(ShareJournals.Reference(purchase)),
                () => ShareReverser.FindProblem(purchase, account, minimums[account.ShareProductId], hasTransferred)?.Message);
        }
    }

    private static CheckoffPaymentCheck Check(decimal amount, bool isReversed, bool isPosted, Func<string?> findProblem) =>
        isReversed ? new(amount, CheckoffPaymentState.Reversed)
        : new(amount, CheckoffPaymentState.Posted, isPosted ? findProblem() : ReversalPlanner.NotInLedger);
}
