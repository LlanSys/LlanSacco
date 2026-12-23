using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Loans.Reversals.Commands;
using LS.Application.Features.Loans.Reversals.Queries;
using LS.SharedKernel.Features.Loans.Reversals.Dtos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Loans.Reversals.Controllers;

/// <summary>The money Loans paid out and received, and the requests to reverse it.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/loans")]
[RequireModule("loans")]
public class LoanReversalsController(ISender sender) : BaseController
{
    [HttpGet("transactions")]
    [RequirePermission("applications.view")]
    public async Task<IActionResult> GetTransactions([FromQuery] LoanTransactionsRequest request, CancellationToken ct) =>
        HandleResponse(await sender.Send(new GetLoanTransactionsQuery(request), ct).ConfigureAwait(false));

    [HttpGet("reversals")]
    [RequirePermission("loans-transactions.reverse", "loans-transactions.reverse.approve")]
    public async Task<IActionResult> GetReversals([FromQuery] LoanReversalsRequest request, CancellationToken ct) =>
        HandleResponse(await sender.Send(new GetLoanReversalsQuery(request), ct).ConfigureAwait(false));

    [HttpPost("reversals")]
    [RequirePermission("loans-transactions.reverse")]
    public async Task<IActionResult> RequestReversal([FromBody] RequestLoanReversalRequest request, CancellationToken ct) =>
        HandleResponse(await sender.Send(new RequestLoanReversalCommand(request), ct).ConfigureAwait(false));

    [HttpPost("reversals/{id:guid}/approve")]
    [RequirePermission("loans-transactions.reverse.approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct) =>
        HandleResponse(await sender.Send(new ApproveLoanReversalCommand(id), ct).ConfigureAwait(false));

    [HttpPost("reversals/{id:guid}/reject")]
    [RequirePermission("loans-transactions.reverse.approve")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] DecideLoanReversalRequest request, CancellationToken ct) =>
        HandleResponse(await sender.Send(new RejectLoanReversalCommand(id, request.Reason), ct).ConfigureAwait(false));

    [HttpPost("reversals/{id:guid}/withdraw")]
    [RequirePermission("loans-transactions.reverse")]
    public async Task<IActionResult> Withdraw(Guid id, [FromBody] DecideLoanReversalRequest request, CancellationToken ct) =>
        HandleResponse(await sender.Send(new WithdrawLoanReversalCommand(id, request.Reason), ct).ConfigureAwait(false));
}
