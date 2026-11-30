using Asp.Versioning;
using LS.Api.Common.Controllers;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Middleware;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace LS.Api.Features.ControlPlane.Tenants.Controllers;

/// <summary>
/// Tells a UI which workspace its address belongs to, before anyone signs in. The tenant was already resolved and
/// validated by <see cref="TenantResolutionMiddleware"/>; this only describes it.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/workspaces")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WorkspacesController(IControlPlaneUnitOfWork controlPlane, IOptions<OrgSettings> orgSettings) : BaseController
{
    [HttpGet("resolve")]
    [AllowAnonymous]
    public async Task<IActionResult> Resolve(CancellationToken cancellationToken)
    {
        var bound = HttpContext.Items.TryGetValue(TenantResolutionMiddleware.FrontendTenantItem, out var frontendTenant)
            && frontendTenant is Guid;
        var tenantId = bound ? (Guid)frontendTenant!
            : HttpContext.Items.TryGetValue(TenantResolutionMiddleware.ResolvedTenantItem, out var resolved) && resolved is Guid selected
                ? selected
                : orgSettings.Value.DefaultTenantId;

        var tenant = await controlPlane.TenantRepository.FirstOrDefaultAsync(
            item => item.Id == tenantId && item.Status == TenantStatus.Active, cancellationToken).ConfigureAwait(false);

        return HandleResponse(tenant is null
            ? AppResponses.NotFound<WorkspaceInfoResponse>("Workspace is not available.")
            : AppResponses.Success(new WorkspaceInfoResponse(tenant.Id, tenant.Identifier, tenant.DisplayName, bound)));
    }
}
