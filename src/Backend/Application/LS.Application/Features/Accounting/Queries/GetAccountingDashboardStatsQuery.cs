using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

public record GetAccountingDashboardStatsQuery() : IRequest<AppResponse<AccountingDashboardStatsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Accounting totals reflect newly posted journals and background accounting events.";
}

internal class GetAccountingDashboardStatsQueryHandler(IAccountingUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<GetAccountingDashboardStatsQuery, AppResponse<AccountingDashboardStatsResponse>>
{
    public async Task<AppResponse<AccountingDashboardStatsResponse>> Handle(GetAccountingDashboardStatsQuery request, CancellationToken cancellationToken)
    {
        var accounts = await unitOfWork.AccountRepository.ListAsync(
            q => q.Select(a => new { a.Id, a.AccountType }),
            cancellationToken)
            .ConfigureAwait(false);

        var idsByType = accounts.ToLookup(a => a.AccountType, a => a.Id);

        // Balances are debit less credit, so credit-balance types (liabilities and revenue) are negated.
        decimal Debit(Dictionary<Guid, decimal> balances, AccountType type) => idsByType[type].Sum(id => balances.GetValueOrDefault(id));

        var now = clock.GetUtcNow();
        var months = new DashboardMonths(now, 6);
        var today = await unitOfWork.AccountRepository.GetAccountBalancesAsync(now, cancellationToken).ConfigureAwait(false);
        var year = await unitOfWork.AccountRepository.GetAccountBalancesAsync(months.YearStart, now, cancellationToken).ConfigureAwait(false);
        var pending = await unitOfWork.JournalRepository.CountAsync(
            j => j.Status == JournalStatus.Draft || j.Status == JournalStatus.PendingApproval,
            cancellationToken)
            .ConfigureAwait(false);

        var income = new List<DashboardPointResponse>();
        var expenses = new List<DashboardPointResponse>();

        foreach (var (label, from, to) in months.Ranges)
        {
            var month = await unitOfWork.AccountRepository.GetAccountBalancesAsync(from, to, cancellationToken).ConfigureAwait(false);
            income.Add(new DashboardPointResponse(label, -Debit(month, AccountType.Revenue)));
            expenses.Add(new DashboardPointResponse(label, Debit(month, AccountType.Expense)));
        }

        return AppResponses.Success(new AccountingDashboardStatsResponse(
            TotalAssets: Debit(today, AccountType.Asset),
            TotalLiabilities: -Debit(today, AccountType.Liability),
            NetIncomeYtd: -Debit(year, AccountType.Revenue) - Debit(year, AccountType.Expense),
            PendingTransactions: pending,
            IncomeByMonth: income,
            ExpensesByMonth: expenses));
    }
}
