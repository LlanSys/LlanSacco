using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.IAM.ExternalSignIn.Commands;
using LS.Application.Features.IAM.ExternalSignIn.Queries;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.ControlPlane.Tenants.Controllers;

/// <summary>Platform staff view and dispute release of a workspace's sign-in directory bindings. Ported from StarterTemplate.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/control-plane/tenants/{tenantId:guid}/sign-in-bindings")]
[ApiController]
[Authorize]
public sealed class TenantSignInBindingsController(ISender sender) : BaseController
{
    [HttpGet]
    [RequirePermission(PlatformPermissions.ViewTenants)]
    public async Task<IActionResult> GetBindings(Guid tenantId, CancellationToken cancellationToken)
    {
        return HandleResponse(await sender.Send(new GetWorkspaceSignInBindingsQuery(tenantId), cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpPost("{bindingId:guid}/release")]
    [RequirePermission(PlatformPermissions.ReleaseSignInBinding)]
    public async Task<IActionResult> Release(
        Guid tenantId,
        Guid bindingId,
        ReleaseSignInBindingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return HandleResponse(await sender.Send(
            new ReleaseSignInBindingCommand(tenantId, bindingId, request.Reason),
            cancellationToken)
            .ConfigureAwait(false));
    }
}
