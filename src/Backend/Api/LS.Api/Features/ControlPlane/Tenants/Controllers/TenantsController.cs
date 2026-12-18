using LS.SharedKernel.Features.ControlPlane;
using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Api.Features.ControlPlane.Tenants.Dtos;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Queries;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.ControlPlane.Tenants.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/control-plane/tenants")]
[ApiController]
[Authorize]
public sealed class TenantsController(ISender sender) : BaseController
{
    [HttpGet]
    [RequirePermission(PlatformPermissions.ViewTenants)]
    public async Task<IActionResult> GetAllTenants()
        => HandleResponse(await sender.Send(new GetAllTenantsQuery()).ConfigureAwait(false));

    [HttpGet("{id:guid}")]
    [RequirePermission(PlatformPermissions.ViewTenants)]
    public async Task<IActionResult> GetTenantById(Guid id)
        => HandleResponse(await sender.Send(new GetTenantByIdQuery(id)).ConfigureAwait(false));

    [HttpPost]
    [RequirePermission(PlatformPermissions.CreateTenants)]
    public async Task<IActionResult> CreateTenant(CreateTenantRequest request)
    {
        var response = await sender.Send(new CreateTenantCommand(request)).ConfigureAwait(false);
        return HandleResponse(response, onSuccess: r => 
        {
            if (string.Equals(r.Data?.Status, "Provisioning", StringComparison.OrdinalIgnoreCase))
            {
                return Accepted(r);
            }
            
            return Ok(r);
        });
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(PlatformPermissions.EditTenants)]
    public async Task<IActionResult> UpdateTenant(Guid id, UpdateTenantRequest request)
        => HandleResponse(await sender.Send(new UpdateTenantCommand(id, request)).ConfigureAwait(false));

    [HttpPost("{id:guid}/administrator-invitations")]
    [RequirePermission(PlatformPermissions.ManageTenantAdministrators)]
    public async Task<IActionResult> InviteAdministrator(Guid id, InviteTenantAdministratorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return HandleResponse(await sender.Send(
            new InviteTenantAdministratorCommand(id, request.Email, request.FirstName, request.LastName), cancellationToken).ConfigureAwait(false));
    }

    [HttpPut("{id:guid}/frontend-address")]
    [RequirePermission(PlatformPermissions.EditTenants)]
    public async Task<IActionResult> SetFrontendAddress(Guid id, SetTenantFrontendAddressRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return HandleResponse(await sender.Send(new SetTenantFrontendAddressCommand(id, request.Origin), cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/activate")]
    [RequirePermission(PlatformPermissions.ManageTenantLifecycle)]
    public async Task<IActionResult> ActivateTenant(Guid id)
        => HandleResponse(await sender.Send(new ActivateTenantCommand(id)).ConfigureAwait(false));

    [HttpPost("{id:guid}/suspend")]
    [RequirePermission(PlatformPermissions.ManageTenantLifecycle)]
    public async Task<IActionResult> SuspendTenant(Guid id)
        => HandleResponse(await sender.Send(new SuspendTenantCommand(id)).ConfigureAwait(false));

    [HttpPost("{id:guid}/approve-kyc")]
    [RequirePermission(PlatformPermissions.ApproveKyc)]
    public async Task<IActionResult> ApproveKYC(Guid id)
        => HandleResponse(await sender.Send(new ApproveTenantKYCCommand(id)).ConfigureAwait(false));

    [HttpGet("{id:guid}/modules")]
    [RequirePermission(PlatformPermissions.ManageTenantModules)]
    public async Task<IActionResult> Modules(Guid id, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new GetTenantModulesQuery(id), cancellationToken).ConfigureAwait(false));

    [HttpGet("role-template-reviews")]
    [RequirePermission(PlatformPermissions.ViewModules)]
    public async Task<IActionResult> RoleTemplateReviews(CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new GetRoleTemplateReviewsQuery(), cancellationToken).ConfigureAwait(false));

    [HttpPost("{id:guid}/modules")]
    [RequirePermission(PlatformPermissions.ManageTenantModules)]
    public async Task<IActionResult> AddModule(Guid id, AddTenantModuleRequest request)
        => HandleResponse(await sender.Send(new AddTenantModuleCommand(id, request)).ConfigureAwait(false));

    [HttpGet("{id:guid}/modules/{moduleKey}/access-preview")]
    [RequirePermission(PlatformPermissions.ManageTenantModules)]
    public async Task<IActionResult> PreviewModule(Guid id, string moduleKey, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new PreviewTenantModuleQuery(id, moduleKey), cancellationToken).ConfigureAwait(false));

    [HttpDelete("{id:guid}/modules/{moduleKey}")]
    [RequirePermission(PlatformPermissions.ManageTenantModules)]
    public async Task<IActionResult> RemoveModule(Guid id, string moduleKey)
        => HandleResponse(await sender.Send(new RemoveTenantModuleCommand(id, new RemoveTenantModuleRequest { ModuleKey = moduleKey })).ConfigureAwait(false));

    [HttpPost("{id:guid}/stamp-migration")]
    [RequirePermission(PlatformPermissions.MigrateTenants)]
    public async Task<IActionResult> MigrateStamp(Guid id, MigrateTenantStampRequest request)
        => HandleResponse(await sender.Send(new MigrateTenantStampCommand(id, request.NewDeploymentStampId, request.NewDatabaseConnectionString)).ConfigureAwait(false));
}
