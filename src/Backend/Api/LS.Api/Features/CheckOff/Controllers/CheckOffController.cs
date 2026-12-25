using LS.SharedKernel.Features.CheckOff.Dtos;
using LS.Application.Features.Membership.Queries;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.CheckOff.Commands.Batches;
using LS.Application.Features.CheckOff.Commands.Employers;
using LS.Application.Features.CheckOff.Queries.Batches;
using LS.Application.Features.CheckOff.Queries.Employers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.CheckOff.Controllers;

[Route("api/checkoff")]
[Authorize]
[RequireModule("checkoff")]
public class CheckOffController(IMediator mediator) : BaseController
{
    [HttpGet("employers")]
    [RequirePermission("checkoff.view")]
    public async Task<IActionResult> GetEmployers()
    {
        var query = new GetEmployersQuery();
        var response = await mediator.Send(query, HttpContext.RequestAborted).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpGet("batches")]
    [RequirePermission("checkoff.view")]
    public async Task<IActionResult> GetBatches()
    {
        var query = new GetCheckoffBatchesQuery();
        var response = await mediator.Send(query, HttpContext.RequestAborted).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpGet("batches/{batchId:guid}")]
    [RequirePermission("checkoff.view")]
    public async Task<IActionResult> GetBatchDetails(Guid batchId)
    {
        var query = new GetCheckoffBatchDetailsQuery(batchId);
        var response = await mediator.Send(query, HttpContext.RequestAborted).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("batches/upload")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> UploadBatch([FromBody] UploadCheckoffBatchRequest request)
    {
        var response = await mediator.Send(new UploadCheckoffBatchCommand(request), HttpContext.RequestAborted).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("batches/{batchId:guid}/validate")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> ValidateBatch(Guid batchId)
    {
        var command = new ValidateCheckoffBatchCommand(batchId);
        var response = await mediator.Send(command, HttpContext.RequestAborted).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("batches/{batchId:guid}/post")]
    [RequirePermission("checkoff.post")]
    public async Task<IActionResult> PostBatch(Guid batchId)
    {
        var command = new PostCheckoffBatchCommand(batchId);
        var response = await mediator.Send(command, HttpContext.RequestAborted).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("batches/{batchId:guid}/cancel")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> CancelBatch(Guid batchId, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new CancelCheckoffBatchCommand(batchId), cancellationToken).ConfigureAwait(false));

    [HttpPost("batches/{batchId:guid}/retry")]
    [RequirePermission("checkoff.post")]
    public async Task<IActionResult> RetryBatch(Guid batchId, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new RetryCheckoffBatchCommand(batchId), cancellationToken).ConfigureAwait(false));

    [HttpPost("batches/{batchId:guid}/rows/{rowId:guid}/leave-out")]
    [RequirePermission("checkoff.post")]
    public async Task<IActionResult> LeaveOutLine(Guid batchId, Guid rowId, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new LeaveOutCheckoffLineCommand(batchId, rowId), cancellationToken).ConfigureAwait(false));

    [HttpGet("employers/{employerId:guid}")]
    [RequirePermission("checkoff.view")]
    public async Task<IActionResult> GetEmployer(Guid employerId, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new GetEmployerDetailsQuery(employerId), cancellationToken).ConfigureAwait(false));

    [HttpPost("employers")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> RegisterEmployer([FromBody] EmployerRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new RegisterEmployerCommand(request), cancellationToken).ConfigureAwait(false));

    [HttpPut("employers/{employerId:guid}")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> UpdateEmployer(Guid employerId, [FromBody] EmployerRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new UpdateEmployerCommand(employerId, request), cancellationToken).ConfigureAwait(false));

    [HttpPost("employers/{employerId:guid}/members")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> LinkMember(Guid employerId, [FromBody] LinkMemberRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new LinkMemberToEmployerCommand(employerId, request), cancellationToken).ConfigureAwait(false));

    [HttpPost("employers/{employerId:guid}/payments")]
    [RequirePermission("checkoff.post")]
    public async Task<IActionResult> RecordPayment(Guid employerId, [FromBody] EmployerPaymentRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new RecordEmployerPaymentCommand(employerId, request), cancellationToken).ConfigureAwait(false));

    [HttpDelete("employments/{employmentId:guid}")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> EndEmployment(Guid employmentId, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new EndEmploymentCommand(employmentId), cancellationToken).ConfigureAwait(false));

    [HttpPut("employments/{employmentId:guid}/instruction")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> SetInstruction(Guid employmentId, [FromBody] CheckoffInstructionRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new SetCheckoffInstructionCommand(employmentId, request), cancellationToken).ConfigureAwait(false));

    [HttpGet("member-options")]
    [RequirePermission("checkoff.prepare")]
    public async Task<IActionResult> FindMembers([FromQuery] string search, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new GetGuarantorMemberOptionsQuery(search), cancellationToken).ConfigureAwait(false));
}
