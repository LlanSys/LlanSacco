using LS.Domain.Features.Loans.Reversals;
using LS.Domain.Features.Loans.Reversals.Contracts.Repositories;
using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Persistence.Common;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Loans.DataContext;
using Microsoft.EntityFrameworkCore;

namespace LS.Persistence.Features.Loans.Reversals.Repositories;

internal sealed class LoanReversalRepository(LoansDBContext context) : Repository<LoanReversal>(context), ILoanReversalRepository
{
    private readonly LoansDBContext _loans = context;

    public async Task<(IReadOnlyList<LoanTransactionRow> Rows, int Total)> ListTransactionsAsync(
        LoanTransactionFilter filter, int skip, int take, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var rows = Filter(Repayments().Concat(Disbursements()).Concat(ReversedDisbursements()), filter);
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

    private IQueryable<LoanTransactionRow> Filter(IQueryable<LoanTransactionRow> rows, LoanTransactionFilter filter)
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
        Guid[] members = [.. filter.MemberIds];

        // LIKE elsewhere follows the column's collation, whose default ignores case, as in TextSearch.
        return _loans.Database.IsNpgsql()
            ? rows.Where(row => EF.Functions.ILike(row.Reference!, pattern, "\\")
                || EF.Functions.ILike(row.LoanNumber, pattern, "\\")
                || members.Contains(row.MemberId))
            : rows.Where(row => EF.Functions.Like(row.Reference!, pattern, "\\")
                || EF.Functions.Like(row.LoanNumber, pattern, "\\")
                || members.Contains(row.MemberId));
    }

    private IQueryable<LoanTransactionRow> Repayments() =>
        from repayment in _loans.LoanRepayments.AsNoTracking()
        join loan in _loans.LoanApplications on repayment.LoanApplicationId equals loan.Id
        select new LoanTransactionRow
        {
            Id = repayment.Id,
            Kind = _loans.GuarantorRecoveries.Any(recovery => recovery.Id == repayment.Id)
                ? LoanTransactionKind.GuarantorRecovery
                : LoanTransactionKind.Repayment,
            MemberId = loan.MemberId,
            LoanNumber = loan.ApplicationNumber,
            Reference = repayment.ReceiptNumber,
            Amount = repayment.TotalAmount,
            RecordedAt = repayment.PaymentDate,
            PostedBy = _loans.GuarantorRecoveries
                .Where(recovery => recovery.Id == repayment.Id)
                .Select(recovery => recovery.ApprovedBy)
                .FirstOrDefault() ?? repayment.CreatedBy,
            ReversedAt = repayment.ReversedAt
        };

    // Loans brought in at cutover were paid out elsewhere.
    private IQueryable<LoanTransactionRow> Disbursements() =>
        from loan in _loans.LoanApplications.AsNoTracking()
        where loan.DisbursementDate != null && loan.OpeningBalanceCutoff == null
        select new LoanTransactionRow
        {
            Id = loan.Id,
            Kind = LoanTransactionKind.Disbursement,
            MemberId = loan.MemberId,
            LoanNumber = loan.ApplicationNumber,
            Reference = null,
            Amount = loan.PrincipalAmount,
            RecordedAt = loan.DisbursementDate!.Value,
            PostedBy = loan.DisbursementRequestedBy,
            ReversedAt = null
        };

    // The loan forgets a disbursement that was reversed, so its reversal keeps it in the list.
    private IQueryable<LoanTransactionRow> ReversedDisbursements() =>
        from reversal in _loans.LoanReversals.AsNoTracking()
        join loan in _loans.LoanApplications on reversal.LoanId equals loan.Id
        where reversal.Kind == LoanTransactionKind.Disbursement && reversal.Status == LoanReversalStatus.Approved
        select new LoanTransactionRow
        {
            Id = reversal.Id,
            Kind = LoanTransactionKind.Disbursement,
            MemberId = reversal.MemberId,
            LoanNumber = loan.ApplicationNumber,
            Reference = null,
            Amount = reversal.Amount,
            RecordedAt = reversal.TransactionAt,
            PostedBy = reversal.PostedBy,
            ReversedAt = reversal.CompletedAt
        };
}
