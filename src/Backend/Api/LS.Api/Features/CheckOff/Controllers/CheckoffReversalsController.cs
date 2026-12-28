using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.CheckOff.Commands.Reversals;
using LS.Application.Features.CheckOff.Queries.Reversals;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.CheckOff.Controllers;

/// <summary>Requests to reverse posted lines of a batch, or a payment from an employer.</summary>
[Route("api/checkoff")]
[Authorize]
[RequireModule("checkoff")]
public class CheckoffReversalsController(ISender sender) : BaseController
{
    [HttpGet("reversals")]
    [RequirePermission("checkoff.reverse", "checkoff.reverse.approve")]
    public async Task<IActionResult> GetReversals([FromQuery] CheckoffReversalsRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new GetCheckoffReversalsQuery(request), cancellationToken).ConfigureAwait(false));

    [HttpGet("reversals/{reversalId:guid}/lines")]
    [RequirePermission("checkoff.reverse", "checkoff.reverse.approve")]
    public async Task<IActionResult> GetLines(Guid reversalId, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new GetCheckoffReversalLinesQuery(reversalId), cancellationToken).ConfigureAwait(false));

    [HttpGet("batches/{batchId:guid}/reversible-lines")]
    [RequirePermission("checkoff.reverse")]
    public async Task<IActionResult> GetReversibleLines(Guid batchId, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new GetReversibleCheckoffLinesQuery(batchId), cancellationToken).ConfigureAwait(false));

    [HttpPost("batches/{batchId:guid}/reversals")]
    [RequirePermission("checkoff.reverse")]
    public async Task<IActionResult> RequestReversal(Guid batchId, [FromBody] CheckoffReversalRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new RequestCheckoffReversalCommand(batchId, request), cancellationToken).ConfigureAwait(false));

    [HttpPost("payments/{paymentId:guid}/reversals")]
    [RequirePermission("checkoff.reverse")]
    public async Task<IActionResult> RequestPaymentReversal(Guid paymentId, [FromBody] CheckoffReasonRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new RequestEmployerPaymentReversalCommand(paymentId, request.Reason), cancellationToken).ConfigureAwait(false));

    [HttpPost("reversals/{reversalId:guid}/approve")]
    [RequirePermission("checkoff.reverse.approve")]
    public async Task<IActionResult> Approve(Guid reversalId, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new ApproveCheckoffReversalCommand(reversalId), cancellationToken).ConfigureAwait(false));

    [HttpPost("reversals/{reversalId:guid}/reject")]
    [RequirePermission("checkoff.reverse.approve")]
    public async Task<IActionResult> Reject(Guid reversalId, [FromBody] CheckoffReasonRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new RejectCheckoffReversalCommand(reversalId, request.Reason), cancellationToken).ConfigureAwait(false));

    [HttpPost("reversals/{reversalId:guid}/retry")]
    [RequirePermission("checkoff.reverse.approve")]
    public async Task<IActionResult> Retry(Guid reversalId, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new RetryCheckoffReversalCommand(reversalId), cancellationToken).ConfigureAwait(false));

    [HttpPost("reversals/{reversalId:guid}/withdraw")]
    [RequirePermission("checkoff.reverse")]
    public async Task<IActionResult> Withdraw(Guid reversalId, [FromBody] CheckoffReasonRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new WithdrawCheckoffReversalCommand(reversalId, request.Reason), cancellationToken).ConfigureAwait(false));
}
