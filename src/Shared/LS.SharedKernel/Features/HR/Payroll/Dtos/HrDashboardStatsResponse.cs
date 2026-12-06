using LS.SharedKernel.Dtos.Common;

namespace LS.SharedKernel.Features.HR.Payroll.Dtos;

public record HrDashboardStatsResponse(
    int TotalEmployees,
    string NextPayrollPeriod,
    int OpenPayrollPeriods,
    decimal TotalPayrollExpenseThisMonth,
    IReadOnlyList<DashboardPointResponse> GrossPayByMonth,
    IReadOnlyList<DashboardPointResponse> EmployeesByDepartment
);
