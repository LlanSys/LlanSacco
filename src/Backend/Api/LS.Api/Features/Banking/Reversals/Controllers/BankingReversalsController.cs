using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Banking.Reversals.Commands;
using LS.Application.Features.Banking.Reversals.Queries;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Banking.Reversals.Controllers;

/// <summary>What Banking has recorded, and the requests to reverse it.</summary>
[Authorize]
[Route("api/banking")]
[RequireModule("banking")]
public class BankingReversalsController(IMediator mediator) : BaseController
{
    [HttpGet("transactions")]
    [RequirePermission("banking-accounts.view")]
    public async Task<IActionResult> GetTransactions([FromQuery] BankingTransactionsRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetBankingTransactionsQuery(request), ct).ConfigureAwait(false));

    [HttpGet("reversals")]
    [RequirePermission("banking-transactions.reverse", "banking-transactions.reverse.approve")]
    public async Task<IActionResult> GetReversals([FromQuery] BankingReversalsRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetBankingReversalsQuery(request), ct).ConfigureAwait(false));

    [HttpGet("reversals/tills")]
    [RequirePermission("banking-transactions.reverse.approve")]
    public async Task<IActionResult> GetTills(CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetReversalTillsQuery(), ct).ConfigureAwait(false));

    [HttpPost("reversals")]
    [RequirePermission("banking-transactions.reverse")]
    public async Task<IActionResult> RequestReversal([FromBody] RequestBankingReversalRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new RequestBankingReversalCommand(request), ct).ConfigureAwait(false));

    [HttpPost("reversals/{id:guid}/approve")]
    [RequirePermission("banking-transactions.reverse.approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveBankingReversalRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new ApproveBankingReversalCommand(id, request.TellerTillId), ct).ConfigureAwait(false));

    [HttpPost("reversals/{id:guid}/reject")]
    [RequirePermission("banking-transactions.reverse.approve")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] DecideBankingReversalRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new RejectBankingReversalCommand(id, request.Reason), ct).ConfigureAwait(false));

    [HttpPost("reversals/{id:guid}/withdraw")]
    [RequirePermission("banking-transactions.reverse")]
    public async Task<IActionResult> Withdraw(Guid id, [FromBody] DecideBankingReversalRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new WithdrawBankingReversalCommand(id, request.Reason), ct).ConfigureAwait(false));
}
