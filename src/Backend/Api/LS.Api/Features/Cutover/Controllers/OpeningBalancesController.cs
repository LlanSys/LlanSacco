using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Cutover.OpeningBalances.Commands;
using LS.Application.Features.Cutover.OpeningBalances.Queries;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Cutover.Dtos;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Cutover.Controllers;

/// <summary>
/// Opening-balance batches for a cutover: upload, dry run, maker-checker approval and rejection. Posting is a later
/// step; nothing here writes to a subledger or the general ledger.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/cutover/opening-balances")]
[RequireModule("cutover")]
public class OpeningBalancesController(ISender sender) : BaseController
{
    [HttpGet]
    [RequirePermission("opening-balances.view")]
    [ProducesResponseType(typeof(AppResponse<IReadOnlyList<OpeningBalanceBatchResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBatches(CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new GetOpeningBalanceBatchesQuery(), cancellationToken).ConfigureAwait(false));

    [HttpGet("{batchId:guid}")]
    [RequirePermission("opening-balances.view")]
    [ProducesResponseType(typeof(AppResponse<OpeningBalanceBatchDetailResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBatch(Guid batchId, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new GetOpeningBalanceBatchQuery(batchId), cancellationToken).ConfigureAwait(false));

    /// <summary>Stages a batch exactly as uploaded.</summary>
    [HttpPost]
    [RequirePermission("opening-balances.prepare")]
    [RequestSizeLimit(64 * 1024 * 1024)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Upload([FromBody] UploadOpeningBalanceBatchRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new UploadOpeningBalanceBatchCommand(request), cancellationToken).ConfigureAwait(false));

    /// <summary>Runs (or reruns) the dry run: per-row exceptions and the control comparison.</summary>
    [HttpPost("{batchId:guid}/validate")]
    [RequirePermission("opening-balances.prepare")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Validate(Guid batchId, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new ValidateOpeningBalanceBatchCommand(batchId), cancellationToken).ConfigureAwait(false));

    /// <summary>Approves the exact dry-run result. The preparer cannot approve.</summary>
    [HttpPost("{batchId:guid}/approve")]
    [RequirePermission("opening-balances.approve")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Approve(Guid batchId, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new ApproveOpeningBalanceBatchCommand(batchId), cancellationToken).ConfigureAwait(false));

    [HttpPost("{batchId:guid}/reject")]
    [RequirePermission("opening-balances.approve")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reject(Guid batchId, [FromBody] RejectOpeningBalanceBatchRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await sender.Send(new RejectOpeningBalanceBatchCommand(batchId, request.Reason), cancellationToken).ConfigureAwait(false));
}
