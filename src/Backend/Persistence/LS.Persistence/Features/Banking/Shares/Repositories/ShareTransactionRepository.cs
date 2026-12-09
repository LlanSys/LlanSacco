using LS.Domain.Features.Banking.Shares;
using LS.Domain.Features.Banking.Shares.Contracts.Repositories;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Banking.DataContext;
using Microsoft.EntityFrameworkCore;

namespace LS.Persistence.Features.Banking.Shares.Repositories;

internal sealed class ShareTransactionRepository(BankingDBContext context)
    : Repository<ShareTransaction>(context), IShareTransactionRepository
{
    private readonly BankingDBContext _banking = context;

    public async Task<IReadOnlyList<ShareAccountMovement>> ListMovementsAsync(CancellationToken cancellationToken)
    {
        var rows = await (
            from account in _banking.ShareAccounts.AsNoTracking()
            join transaction in _banking.ShareTransactions.AsNoTracking() on account.Id equals transaction.ShareAccountId into transactions
            from transaction in transactions.DefaultIfEmpty()
            select new { account.Id, account.MemberId, account.TotalValue, Transaction = transaction })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.ConvertAll(row => new ShareAccountMovement(
            row.Id,
            row.MemberId,
            row.TotalValue,
            row.Transaction?.TransactionType,
            row.Transaction?.TotalAmount,
            row.Transaction?.TransactionDate));
    }
}
