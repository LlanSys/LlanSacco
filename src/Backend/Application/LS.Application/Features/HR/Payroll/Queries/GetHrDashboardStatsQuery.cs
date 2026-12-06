using System.Globalization;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.HR.Payroll.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.HR.Payroll.Dtos;
using MediatR;

namespace LS.Application.Features.HR.Payroll.Queries;

public record GetHrDashboardStatsQuery() : IRequest<AppResponse<HrDashboardStatsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "HR totals depend on employee, department and payroll changes across workflows.";
}

internal class GetHrDashboardStatsQueryHandler(IHrUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<GetHrDashboardStatsQuery, AppResponse<HrDashboardStatsResponse>>
{
    public async Task<AppResponse<HrDashboardStatsResponse>> Handle(GetHrDashboardStatsQuery request, CancellationToken cancellationToken)
    {
        var staff = await unitOfWork.EmployeeRepository.ListAsync(
            q => q.Where(e => !e.IsDeleted)
                .GroupBy(e => e.DepartmentId)
                .Select(g => new { DepartmentId = g.Key, Count = g.Count() }),
            cancellationToken)
            .ConfigureAwait(false);

        var departments = await unitOfWork.DepartmentRepository.ListAsync(
            q => q.Select(d => new { d.Id, d.Name }),
            cancellationToken)
            .ConfigureAwait(false);

        var departmentNames = departments.ToDictionary(d => d.Id, d => d.Name);
        var periods = await unitOfWork.PayrollPeriodRepository.ListAsync(
            q => q.Select(p => new { p.Id, p.Year, p.Month, p.Status, p.ProcessedAt }),
            cancellationToken)
            .ConfigureAwait(false);

        var payslips = await unitOfWork.PayslipRepository.ListAsync(
            q => q.GroupBy(p => p.PayrollPeriodId).Select(g => new { PeriodId = g.Key, Gross = g.Sum(p => p.GrossPay) }),
            cancellationToken)
            .ConfigureAwait(false);

        var grossByPeriod = payslips.ToDictionary(p => p.PeriodId, p => p.Gross);

        var months = new DashboardMonths(clock.GetUtcNow(), 6);
        var grossByMonth = months.Total(periods.Select(p => (
            new DateTimeOffset(p.Year, p.Month, 1, 0, 0, 0, months.Current.Offset),
            grossByPeriod.GetValueOrDefault(p.Id))));

        var next = periods.Where(p => p.Status == PayrollPeriodStatus.Open && p.ProcessedAt is null)
            .OrderBy(p => p.Year)
            .ThenBy(p => p.Month)
            .FirstOrDefault();

        return AppResponses.Success(new HrDashboardStatsResponse(
            TotalEmployees: staff.Sum(s => s.Count),
            NextPayrollPeriod: next is null
                ? "None open"
                : new DateOnly(next.Year, next.Month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture),
            OpenPayrollPeriods: periods.Count(p => p.Status == PayrollPeriodStatus.Open),
            TotalPayrollExpenseThisMonth: grossByMonth[^1].Value,
            GrossPayByMonth: grossByMonth,
            EmployeesByDepartment: [.. staff.OrderByDescending(s => s.Count)
                .Select(s => new DashboardPointResponse(departmentNames.GetValueOrDefault(s.DepartmentId, "No department"), s.Count))]));
    }
}
