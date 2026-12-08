using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Banking.Deposits;
using LS.Application.Features.Banking.FOSA;
using LS.Application.Features.Banking.Savings;
using LS.Application.Features.Banking.Shares;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Shares.Enums;

namespace LS.Application.Features.Banking.Ledger;

/// <summary>
/// Finds member transactions made before they posted to the ledger. Opening balances are left out because the opening journal
/// covers them. Very recent transactions are left out because their journals may still be on the way.
/// </summary>
public sealed class PastTransactions(IBankingUnitOfWork unitOfWork, IPostedJournals postedJournals, TimeProvider clock)
{
    private static readonly TimeSpan InTransit = TimeSpan.FromHours(1);

    // Fees and penalties are saved as their own transaction together with the withdrawal they belong to.
    private static readonly TimeSpan SavedTogether = TimeSpan.FromSeconds(10);

    public async Task<IReadOnlyList<PastTransaction>> FindAsync(Guid tenantId, DateTimeOffset from, CancellationToken cancellationToken)
    {
        var to = clock.GetUtcNow() - InTransit;
        List<PastTransaction> all =
        [
            .. await SavingsAsync(tenantId, from, to, cancellationToken).ConfigureAwait(false),
            .. await SharesAsync(tenantId, from, to, cancellationToken).ConfigureAwait(false),
            .. await DepositsAsync(tenantId, from, to, cancellationToken).ConfigureAwait(false),
            .. await CounterCashAsync(tenantId, from, to, cancellationToken).ConfigureAwait(false)
        ];

        var posted = await postedJournals.FindAsync(all.ConvertAll(t => t.Journal.Reference), cancellationToken).ConfigureAwait(false);
        return all.Where(t => !posted.Contains(t.Journal.Reference)).ToList();
    }

    private async Task<List<PastTransaction>> SavingsAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        var transactions = await unitOfWork.SavingsTransactionRepository.ListAsync(
            q => q.Where(t => t.TenantId == tenantId && t.CreatedAt >= from && t.CreatedAt < to
                && (t.Type == SavingsTransactionType.Deposit || t.Type == SavingsTransactionType.Withdrawal
                    || t.Type == SavingsTransactionType.Fee)),
            cancellationToken)
            .ConfigureAwait(false);

        var productOf = (await unitOfWork.SavingsAccountRepository.ListAsync(
            q => q.Where(a => a.TenantId == tenantId).Select(a => new { a.Id, a.SavingsProductId }), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(a => a.Id, a => a.SavingsProductId);

        var products = (await unitOfWork.SavingsProductRepository.ListAsync(q => q.Where(p => p.TenantId == tenantId), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(p => p.Id);

        var fees = transactions.Where(t => t.Type == SavingsTransactionType.Fee).ToLookup(t => t.SavingsAccountId);
        var found = new List<PastTransaction>();

        foreach (var transaction in transactions.Where(t => t.Type != SavingsTransactionType.Fee))
        {
            var product = products[productOf[transaction.SavingsAccountId]];

            if (transaction.Type == SavingsTransactionType.Deposit)
            {
                found.Add(new("Savings deposits", transaction.Amount, SavingsJournals.Deposit(tenantId, product, transaction)));
                continue;
            }

            var fee = fees[transaction.SavingsAccountId]
                .Where(f => (f.CreatedAt - transaction.CreatedAt).Duration() < SavedTogether)
                .Select(f => f.Amount)
                .FirstOrDefault();

            found.Add(new("Savings withdrawals", transaction.Amount, SavingsJournals.Withdrawal(tenantId, product, transaction, fee)));
        }

        return found;
    }

    private async Task<List<PastTransaction>> SharesAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        var purchases = await unitOfWork.ShareTransactionRepository.ListAsync(
            q => q.Where(t => t.TenantId == tenantId && t.CreatedAt >= from && t.CreatedAt < to
                && t.TransactionType == ShareTransactionType.Purchase),
            cancellationToken)
            .ConfigureAwait(false);

        var productOf = (await unitOfWork.ShareAccountRepository.ListAsync(
            q => q.Where(a => a.TenantId == tenantId).Select(a => new { a.Id, a.ShareProductId }), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(a => a.Id, a => a.ShareProductId);

        var products = (await unitOfWork.ShareProductRepository.ListAsync(q => q.Where(p => p.TenantId == tenantId), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(p => p.Id);

        return purchases.ConvertAll(t => new PastTransaction(
            "Share purchases",
            t.TotalAmount,
            ShareJournals.Purchase(tenantId, products[productOf[t.ShareAccountId]], t)));
    }

    // Interest is not here: whatever has not been posted is picked up by the nightly run.
    private async Task<List<PastTransaction>> DepositsAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        var transactions = await unitOfWork.DepositTransactionRepository.ListAsync(
            q => q.Where(t => t.TenantId == tenantId && t.CreatedAt >= from && t.CreatedAt < to
                && (t.Type == DepositTransactionType.Deposit || t.Type == DepositTransactionType.Withdrawal
                    || t.Type == DepositTransactionType.Penalty)),
            cancellationToken)
            .ConfigureAwait(false);

        var productOf = (await unitOfWork.DepositAccountRepository.ListAsync(
            q => q.Where(a => a.TenantId == tenantId).Select(a => new { a.Id, a.DepositProductId }), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(a => a.Id, a => a.DepositProductId);

        var products = (await unitOfWork.DepositProductRepository.ListAsync(q => q.Where(p => p.TenantId == tenantId), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(p => p.Id);

        var penalties = transactions.Where(t => t.Type == DepositTransactionType.Penalty).ToLookup(t => t.DepositAccountId);
        var found = new List<PastTransaction>();

        foreach (var transaction in transactions.Where(t => t.Type != DepositTransactionType.Penalty))
        {
            var product = products[productOf[transaction.DepositAccountId]];

            if (transaction.Type == DepositTransactionType.Deposit)
            {
                found.Add(new("Fixed deposits received", transaction.Amount, DepositJournals.Deposit(tenantId, product, transaction)));
                continue;
            }

            var penalty = penalties[transaction.DepositAccountId]
                .Where(p => (p.CreatedAt - transaction.CreatedAt).Duration() < SavedTogether)
                .Select(p => p.Amount)
                .FirstOrDefault();

            found.Add(new(
                "Fixed deposits withdrawn",
                transaction.Amount,
                DepositJournals.Withdrawal(tenantId, product, transaction, penalty)));
        }

        return found;
    }

    private async Task<List<PastTransaction>> CounterCashAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken) =>
        (await unitOfWork.FosaTransactionRepository
            .ListAsync(q => q.Where(t => t.TenantId == tenantId && t.CreatedAt >= from && t.CreatedAt < to), cancellationToken)
            .ConfigureAwait(false))
            .ConvertAll(t => new PastTransaction("Counter cash", t.Amount, FosaJournals.Cash(tenantId, t)));
}
