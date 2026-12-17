using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Savings.Queries;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Banking.Savings.Controllers;

/// <summary>The yearly interest paid to members on their savings.</summary>
[Authorize]
[Route("api/banking/savings-interest")]
[RequireModule("banking")]
public class SavingsInterestController(IMediator mediator) : BaseController
{
    [HttpGet]
    [RequirePermission("dividends.view")]
    public async Task<IActionResult> GetRuns(CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetSavingsInterestRunsQuery(), ct));

    [HttpGet("{id:guid}/allocations")]
    [RequirePermission("dividends.view")]
    public async Task<IActionResult> GetAllocations(Guid id, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetSavingsInterestAllocationsQuery(id), ct));

    [HttpPost]
    [RequirePermission("dividends.manage")]
    public async Task<IActionResult> Prepare(PrepareSavingsInterestRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new PrepareSavingsInterestCommand(request), ct));

    [HttpPost("{id:guid}/cancel")]
    [RequirePermission("dividends.manage")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new CancelSavingsInterestCommand(id), ct));

    /// <summary>Approves the exact amounts prepared. The preparer cannot approve.</summary>
    [HttpPost("{id:guid}/approve")]
    [RequirePermission("dividends.approve")]
    public async Task<IActionResult> Approve(Guid id, ApproveSavingsInterestRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new ApproveSavingsInterestCommand(id, request), ct));

    [HttpPost("{id:guid}/pay")]
    [RequirePermission("dividends.approve")]
    public async Task<IActionResult> Pay(Guid id, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new PaySavingsInterestCommand(id), ct));
}
