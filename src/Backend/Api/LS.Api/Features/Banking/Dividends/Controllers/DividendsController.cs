using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Banking.Dividends.Commands;
using LS.Application.Features.Banking.Dividends.Queries;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Banking.Dividends.Controllers;

/// <summary>The yearly dividend paid to members on their shares.</summary>
[Authorize]
[Route("api/banking/dividends")]
[RequireModule("banking")]
public class DividendsController(IMediator mediator) : BaseController
{
    [HttpGet]
    [RequirePermission("dividends.view")]
    public async Task<IActionResult> GetRuns(CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetDividendRunsQuery(), ct));

    [HttpGet("surplus/{year:int}")]
    [RequirePermission("dividends.view")]
    public async Task<IActionResult> GetSurplus(int year, [FromQuery] decimal dividend, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetDividendSurplusQuery(year, dividend), ct));

    /// <summary>Moves the required part of a locked year's surplus to the statutory reserve.</summary>
    [HttpPost("reserve")]
    [RequirePermission("dividends.manage")]
    public async Task<IActionResult> RecordReserveTransfer(RecordReserveTransferRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new RecordReserveTransferCommand(request), ct));

    [HttpGet("{id:guid}/allocations")]
    [RequirePermission("dividends.view")]
    public async Task<IActionResult> GetAllocations(Guid id, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetDividendAllocationsQuery(id), ct));

    [HttpPost]
    [RequirePermission("dividends.manage")]
    public async Task<IActionResult> Prepare(PrepareDividendRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new PrepareDividendCommand(request), ct));

    [HttpPost("{id:guid}/cancel")]
    [RequirePermission("dividends.manage")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new CancelDividendCommand(id), ct));

    /// <summary>Approves the exact amounts prepared. The preparer cannot approve.</summary>
    [HttpPost("{id:guid}/approve")]
    [RequirePermission("dividends.approve")]
    public async Task<IActionResult> Approve(Guid id, ApproveDividendRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new ApproveDividendCommand(id, request), ct));

    [HttpPost("{id:guid}/pay")]
    [RequirePermission("dividends.approve")]
    public async Task<IActionResult> Pay(Guid id, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new PayDividendCommand(id), ct));
}
