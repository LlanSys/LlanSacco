using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Api.Features.ControlPlane.Tenants.Dtos;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.ControlPlane.Tenants.Controllers;

/// <summary>
/// Receives the result of one isolated-stamp provisioning attempt from the provisioning workflow.
/// Only the pinned GitHub Actions OIDC identity can call it; IAM sessions and permissions cannot.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/control-plane/provisioning/{tenantId:guid}/attempts/{operationId:guid}")]
[Authorize(Policy = StampProvisioningAuthentication.Policy)]
public sealed class StampProvisioningController(ISender sender) : BaseController
{
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Complete(
        [FromRoute] Guid tenantId,
        [FromRoute] Guid operationId,
        [FromBody] CompleteTenantProvisioningRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.OperationId.HasValue && request.OperationId.Value != operationId)
        {
            return BadRequest("The provisioning attempt does not match this request.");
        }

        return HandleResponse(await sender.Send(new CompleteTenantProvisioningCommand(
            tenantId,
            request.DatabaseConnectionString ?? string.Empty,
            request.ApplicationInsightsKey ?? string.Empty,
            operationId,
            request.Succeeded,
            request.DatabaseProvider,
            request.ClientOrigin), cancellationToken).ConfigureAwait(false));
    }
}
