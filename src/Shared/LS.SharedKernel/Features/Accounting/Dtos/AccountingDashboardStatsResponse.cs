using LS.SharedKernel.Dtos.Common;

namespace LS.SharedKernel.Features.Accounting.Dtos;

public record AccountingDashboardStatsResponse(
    decimal TotalAssets,
    decimal TotalLiabilities,
    decimal NetIncomeYtd,
    int PendingTransactions,
    IReadOnlyList<DashboardPointResponse> IncomeByMonth,
    IReadOnlyList<DashboardPointResponse> ExpensesByMonth
);
