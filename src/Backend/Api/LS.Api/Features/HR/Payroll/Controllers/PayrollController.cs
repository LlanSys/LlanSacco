using Asp.Versioning;
using System.Security.Claims;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.HR.Payroll.Commands;
using LS.Application.Features.HR.Payroll.Queries;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.HR.Payroll.Dtos;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.HR.Payroll.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/hr/payroll")]
[ApiController]
[RequireModule("hr")]
public sealed class PayrollController(ISender sender) : BaseController
{
    [HttpPost("run")]
    [RequirePermission("hr.payroll.run")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RunPayroll([FromBody] RunPayrollRequest request, CancellationToken cancellationToken)
    {
        var response = await sender.Send(new RunPayrollCommand(request.PayrollPeriodId), cancellationToken);
        return HandleResponse(response);
    }

    [HttpGet("/api/v{version:apiVersion}/hr/dashboard-stats")]
    [RequirePermission("hr.payroll.view")]
    [ProducesResponseType(typeof(AppResponse<HrDashboardStatsResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboardStats(CancellationToken cancellationToken)
    {
        var response = await sender.Send(new GetHrDashboardStatsQuery(), cancellationToken);
        return HandleResponse(response);
    }

    [HttpPost("close-period")]
    [RequirePermission("hr.payroll.close")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ClosePayrollPeriod([FromBody] ClosePayrollPeriodRequest request, CancellationToken cancellationToken)
    {
        var response = await sender.Send(new ClosePayrollPeriodCommand(request.PayrollPeriodId), cancellationToken);
        return HandleResponse(response);
    }

    [HttpGet("periods")]
    [RequirePermission("hr.payroll.view")]
    [ProducesResponseType(typeof(AppResponse<IEnumerable<PayrollPeriodResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetPayrollPeriods([FromQuery] GetPayrollPeriodsRequest request, CancellationToken cancellationToken)
    {
        var response = await sender.Send(new GetPayrollPeriodsQuery(), cancellationToken);
        return HandleResponse(response);
    }

    [HttpGet("configuration")]
    [RequirePermission("hr.payroll.settings")]
    [ProducesResponseType(typeof(AppResponse<PayrollStatutoryConfigurationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetConfiguration(CancellationToken cancellationToken)
    {
        var response = await sender.Send(new GetPayrollConfigurationQuery(), cancellationToken);
        return HandleResponse(response);
    }

    [HttpPost("configuration")]
    [RequirePermission("hr.payroll.settings")]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateConfiguration([FromBody] UpdatePayrollConfigurationRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdatePayrollConfigurationCommand(
            request.NssfTier1Limit,
            request.NssfTier2Limit,
            request.NssfRate,
            request.ShifRate,
            request.HousingLevyRate,
            request.PersonalReliefAmount,
            request.PayeTaxBands,
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? LS.Domain.Shared.Contracts.Common.ICurrentActorProvider.SystemActor
        );

        var response = await sender.Send(command, cancellationToken);
        return HandleResponse(response);
    }

    [HttpGet("periods/{id}/payslips")]
    [RequirePermission("hr.payroll.view")]
    [ProducesResponseType(typeof(AppResponse<IEnumerable<PayslipResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetPayslips(Guid id, CancellationToken cancellationToken)
    {
        var response = await sender.Send(new GetPayslipsByPeriodQuery(id), cancellationToken);
        return HandleResponse(response);
    }
}
