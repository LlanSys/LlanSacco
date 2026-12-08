using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Contracts.Repositories;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Banking.DataContext;
using Microsoft.EntityFrameworkCore;

namespace LS.Persistence.Features.Banking.Savings.Repositories;

internal sealed class SavingsTransactionRepository(BankingDBContext context)
    : Repository<SavingsTransaction>(context), ISavingsTransactionRepository
{
    private readonly BankingDBContext _banking = context;

    public Task<decimal> GetProductBalanceAsync(Guid savingsProductId, DateTimeOffset before, CancellationToken cancellationToken)
    {
        var reductions = SavingsInterestMath.Reductions.ToArray();

        return (from account in _banking.SavingsAccounts.AsNoTracking()
                join transaction in _banking.SavingsTransactions.AsNoTracking() on account.Id equals transaction.SavingsAccountId
                where account.SavingsProductId == savingsProductId && (transaction.EffectiveAt ?? transaction.CreatedAt) < before
                select reductions.Contains(transaction.Type) ? -transaction.Amount : transaction.Amount)
            .SumAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SavingsAccountMovement>> ListMovementsAsync(Guid savingsProductId, CancellationToken cancellationToken)
    {
        var rows = await (
            from account in _banking.SavingsAccounts.AsNoTracking()
            join transaction in _banking.SavingsTransactions.AsNoTracking() on account.Id equals transaction.SavingsAccountId into transactions
            from transaction in transactions.DefaultIfEmpty()
            where account.SavingsProductId == savingsProductId
            select new { account.Id, account.MemberId, account.Balance, Transaction = transaction })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.ConvertAll(row => new SavingsAccountMovement(
            row.Id,
            row.MemberId,
            row.Balance,
            row.Transaction?.Type,
            row.Transaction?.Amount,
            row.Transaction?.EffectiveAt ?? row.Transaction?.CreatedAt,
            row.Transaction?.ExternalReferenceId));
    }
}
