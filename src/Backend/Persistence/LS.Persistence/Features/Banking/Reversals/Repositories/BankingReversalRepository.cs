using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Features.Banking.Reversals;
using LS.Domain.Features.Banking.Reversals.Contracts.Repositories;
using LS.Domain.Features.Banking.Reversals.Entities;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Shares.Enums;
using LS.Persistence.Common;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Banking.DataContext;
using Microsoft.EntityFrameworkCore;

namespace LS.Persistence.Features.Banking.Reversals.Repositories;

internal sealed class BankingReversalRepository(BankingDBContext context)
    : Repository<BankingReversal>(context), IBankingReversalRepository
{
    private readonly BankingDBContext _banking = context;

    public async Task<(IReadOnlyList<BankingTransactionRow> Rows, int Total)> ListTransactionsAsync(
        BankingTransactionFilter filter, int skip, int take, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var rows = Filter(
            Savings().Concat(TermDeposits()).Concat(Shares()).Concat(Counter()).Concat(Cash()).Concat(VaultTransfers()).Concat(TillVariances()),
            filter);

        var total = await rows.CountAsync(cancellationToken).ConfigureAwait(false);
        var page = await rows
            .OrderByDescending(row => row.RecordedAt)
            .ThenByDescending(row => row.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (page, total);
    }

    private IQueryable<BankingTransactionRow> Filter(IQueryable<BankingTransactionRow> rows, BankingTransactionFilter filter)
    {
        if (filter.Kind is { } kind)
        {
            rows = rows.Where(row => row.Kind == kind);
        }

        if (filter.From is { } from)
        {
            rows = rows.Where(row => row.RecordedAt >= from);
        }

        if (filter.To is { } to)
        {
            rows = rows.Where(row => row.RecordedAt <= to);
        }

        if (string.IsNullOrWhiteSpace(filter.Text))
        {
            return rows;
        }

        var pattern = TextSearch.ContainsPattern(filter.Text);
        Guid?[] members = [.. filter.MemberIds.Select(id => (Guid?)id)];

        // LIKE elsewhere follows the column's collation, whose default ignores case, as in TextSearch.
        return _banking.Database.IsNpgsql()
            ? rows.Where(row => EF.Functions.ILike(row.Reference!, pattern, "\\") || members.Contains(row.MemberId))
            : rows.Where(row => EF.Functions.Like(row.Reference!, pattern, "\\") || members.Contains(row.MemberId));
    }

    private IQueryable<BankingTransactionRow> Savings() =>
        from transaction in _banking.SavingsTransactions.AsNoTracking()
        join account in _banking.SavingsAccounts on transaction.SavingsAccountId equals account.Id
        join product in _banking.SavingsProducts on account.SavingsProductId equals product.Id
        select new BankingTransactionRow
        {
            Id = transaction.Id,
            Kind = transaction.ReversalOfId != null ? BankingTransactionKind.Reversal
                : transaction.Type == SavingsTransactionType.Deposit ? BankingTransactionKind.SavingsDeposit
                : transaction.Type == SavingsTransactionType.Withdrawal ? BankingTransactionKind.SavingsWithdrawal
                : transaction.Type == SavingsTransactionType.Fee ? BankingTransactionKind.SavingsFee
                : transaction.Type == SavingsTransactionType.Interest ? BankingTransactionKind.SavingsInterest
                : transaction.Type == SavingsTransactionType.Dividend ? BankingTransactionKind.Dividend
                : transaction.Type == SavingsTransactionType.WithholdingTax ? BankingTransactionKind.WithholdingTax
                : transaction.Type == SavingsTransactionType.GuarantorRecovery ? BankingTransactionKind.GuarantorRecovery
                : BankingTransactionKind.OpeningBalance,
            MemberId = account.MemberId,
            Account = product.Name,
            Amount = transaction.Amount,
            Reference = transaction.ExternalReferenceId,
            RecordedAt = transaction.CreatedAt,
            PostedBy = transaction.CreatedBy,
            ReversedAt = transaction.ReversedAt
        };

    private IQueryable<BankingTransactionRow> TermDeposits() =>
        from transaction in _banking.DepositTransactions.AsNoTracking()
        join account in _banking.DepositAccounts on transaction.DepositAccountId equals account.Id
        join product in _banking.DepositProducts on account.DepositProductId equals product.Id
        select new BankingTransactionRow
        {
            Id = transaction.Id,
            Kind = transaction.ReversalOfId != null ? BankingTransactionKind.Reversal
                : transaction.Type == DepositTransactionType.Deposit ? BankingTransactionKind.TermDeposit
                : transaction.Type == DepositTransactionType.Withdrawal ? BankingTransactionKind.TermDepositWithdrawal
                : transaction.Type == DepositTransactionType.Penalty ? BankingTransactionKind.TermDepositPenalty
                : transaction.Type == DepositTransactionType.InterestAccrual ? BankingTransactionKind.TermDepositInterest
                : transaction.Type == DepositTransactionType.WithholdingTax ? BankingTransactionKind.WithholdingTax
                : BankingTransactionKind.OpeningBalance,
            MemberId = account.MemberId,
            Account = product.Name,
            Amount = transaction.Amount,
            Reference = transaction.Reference,
            RecordedAt = transaction.CreatedAt,
            PostedBy = transaction.CreatedBy,
            ReversedAt = transaction.ReversedAt
        };

    private IQueryable<BankingTransactionRow> Shares() =>
        from transaction in _banking.ShareTransactions.AsNoTracking()
        join account in _banking.ShareAccounts on transaction.ShareAccountId equals account.Id
        join product in _banking.ShareProducts on account.ShareProductId equals product.Id
        select new BankingTransactionRow
        {
            Id = transaction.Id,
            Kind = transaction.ReversalOfId != null ? BankingTransactionKind.Reversal
                : transaction.TransactionType == ShareTransactionType.Purchase ? BankingTransactionKind.SharePurchase
                : transaction.TransactionType == ShareTransactionType.TransferIn ? BankingTransactionKind.ShareTransfer
                : transaction.TransactionType == ShareTransactionType.TransferOut ? BankingTransactionKind.ShareTransfer
                : transaction.TransactionType == ShareTransactionType.Opening ? BankingTransactionKind.OpeningBalance
                : BankingTransactionKind.ShareAdjustment,
            MemberId = account.MemberId,
            Account = product.Name,
            Amount = transaction.TotalAmount,
            Reference = transaction.ReferenceNumber,
            RecordedAt = transaction.CreatedAt,
            PostedBy = transaction.CreatedBy,
            ReversedAt = transaction.ReversedAt
        };

    private IQueryable<BankingTransactionRow> Counter() =>
        from transaction in _banking.FosaTransactions.AsNoTracking()
        join account in _banking.FosaAccounts on transaction.FosaAccountId equals account.Id into accounts
        from account in accounts.DefaultIfEmpty()
        select new BankingTransactionRow
        {
            Id = transaction.Id,
            Kind = transaction.ReversalOfId != null ? BankingTransactionKind.Reversal
                : transaction.Type == OtcTransactionType.CashDeposit ? BankingTransactionKind.CounterDeposit
                : BankingTransactionKind.CounterWithdrawal,
            MemberId = (Guid?)account.MemberId,
            Account = "FOSA " + account.AccountNumber,
            Amount = transaction.Amount,
            Reference = transaction.Reference,
            RecordedAt = transaction.CreatedAt,
            PostedBy = transaction.CreatedBy,
            ReversedAt = transaction.ReversedAt
        };

    private IQueryable<BankingTransactionRow> Cash() =>
        from movement in _banking.CashMovements.AsNoTracking()
        join vault in _banking.Vaults on movement.VaultId equals vault.Id
        select new BankingTransactionRow
        {
            Id = movement.Id,
            Kind = movement.ReversalOfId != null ? BankingTransactionKind.Reversal
                : movement.Type == CashMovementType.BankToVault ? BankingTransactionKind.BankToVault
                : movement.Type == CashMovementType.VaultToBank ? BankingTransactionKind.VaultToBank
                : movement.Type == CashMovementType.OpeningCash ? BankingTransactionKind.OpeningBalance
                : BankingTransactionKind.CashTransfer,
            MemberId = null,
            Account = vault.Name,
            Amount = movement.Amount,
            Reference = movement.Reference,
            RecordedAt = movement.CreatedAt,
            PostedBy = movement.CreatedBy,
            ReversedAt = movement.ReversedAt
        };

    private IQueryable<BankingTransactionRow> VaultTransfers() =>
        from transfer in _banking.Set<VaultTransfer>().AsNoTracking()
        join vault in _banking.Vaults on transfer.VaultId equals vault.Id
        select new BankingTransactionRow
        {
            Id = transfer.Id,
            Kind = BankingTransactionKind.CashTransfer,
            MemberId = null,
            Account = vault.Name,
            Amount = transfer.Amount,
            Reference = transfer.Remarks,
            RecordedAt = transfer.CreatedAt,
            PostedBy = transfer.CreatedBy,
            ReversedAt = null
        };

    private IQueryable<BankingTransactionRow> TillVariances() =>
        from count in _banking.TillBalancingRecords.AsNoTracking()
        join till in _banking.TellerTills on count.TellerTillId equals till.Id
        where count.PhysicalCount != count.SystemBalance
        select new BankingTransactionRow
        {
            Id = count.Id,
            Kind = BankingTransactionKind.TillVariance,
            MemberId = null,
            Account = till.TillName,
            Amount = Math.Abs(count.PhysicalCount - count.SystemBalance),
            Reference = count.Remarks,
            RecordedAt = count.CreatedAt,
            PostedBy = count.CreatedBy,
            ReversedAt = null
        };
}
