using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Membership.Commands;
using LS.SharedKernel.Features.Membership.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Api.Features.Membership.Controllers;

[Authorize]
[Route("api/v{version:apiVersion}/[controller]")]
[ApiVersion("1.0")]
[ApiController]
[RequireModule("membership")]
public class GuarantorsController(ISender mediator) : BaseController
{
    private readonly ISender _mediator = mediator;

    [HttpPost("requests")]
    [MemberSelfService]
    public async Task<IActionResult> NominateGuarantor([FromBody] NominateGuarantorRequest request, CancellationToken cancellationToken)
    {
        var command = new NominateGuarantorCommand(request);
        var response = await _mediator.Send(command, cancellationToken);
        return HandleResponse(response);
    }

    [HttpPost("requests/{id:guid}/respond")]
    [MemberSelfService]
    public async Task<IActionResult> RespondToGuarantor(Guid id, [FromBody] RespondToGuarantorRequest request, CancellationToken cancellationToken)
    {
        if (id != request.RequestId)
        {
            return BadRequest("Route ID must match Request ID");
        }

        var command = new RespondToGuarantorCommand(request);
        var response = await _mediator.Send(command, cancellationToken);
        return HandleResponse(response);
    }
}
