using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.ControlPlane.Modules.Commands;
using LS.Application.Features.ControlPlane.Modules.Queries;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.ControlPlane.Modules.Controllers;

/// <summary>The platform's modules, their catalogue and flags. Every change here reaches every workspace.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/control-plane/modules")]
[ApiController]
[Authorize]
public sealed class ModulesController(ISender sender) : BaseController
{
    [HttpGet]
    [RequirePermission(PlatformPermissions.ViewModules)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new GetModulesQuery(), cancellationToken).ConfigureAwait(false));

    [HttpPut("{id:guid}")]
    [RequirePermission(PlatformPermissions.ManageModules)]
    public async Task<IActionResult> Save(Guid id, SaveModuleRequest request, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new SaveModuleCommand(id, request), cancellationToken).ConfigureAwait(false));

    [HttpPost("{id:guid}/lifecycle")]
    [RequirePermission(PlatformPermissions.ManageModules)]
    public async Task<IActionResult> ChangeLifecycle(Guid id, ModuleLifecycleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return HandleResponse(await sender.Send(new ChangeModuleLifecycleCommand(id, request.Action), cancellationToken).ConfigureAwait(false));
    }

    [HttpGet("permissions")]
    [RequirePermission(PlatformPermissions.ViewModules)]
    public async Task<IActionResult> Permissions(CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new GetModulePermissionsQuery(), cancellationToken).ConfigureAwait(false));

    [HttpGet("{moduleKey}/catalogue")]
    [RequirePermission(PlatformPermissions.ViewModules)]
    public async Task<IActionResult> Catalogue(string moduleKey, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new GetModuleCatalogueQuery(moduleKey), cancellationToken).ConfigureAwait(false));

    [HttpPut("{moduleKey}/catalogue/{entryId:guid}")]
    [RequirePermission(PlatformPermissions.ManageModules)]
    public async Task<IActionResult> SaveCatalogueEntry(
        string moduleKey, Guid entryId, SaveCatalogueEntryRequest request, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new SaveCatalogueEntryCommand(moduleKey, entryId, request), cancellationToken).ConfigureAwait(false));

    [HttpPost("{moduleKey}/role-templates")]
    [RequirePermission(PlatformPermissions.ManageModules)]
    public async Task<IActionResult> CreateRoleTemplate(string moduleKey, CreateRoleTemplateRequest request, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new CreateRoleTemplateCommand(moduleKey, request), cancellationToken).ConfigureAwait(false));

    [HttpGet("{moduleKey}/flags")]
    [RequirePermission(PlatformPermissions.ViewModules)]
    public async Task<IActionResult> Flags(string moduleKey, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new GetModuleFlagsQuery(moduleKey), cancellationToken).ConfigureAwait(false));

    [HttpPut("{moduleKey}/flags")]
    [RequirePermission(PlatformPermissions.ManageModules)]
    public async Task<IActionResult> SaveFlag(string moduleKey, SaveModuleFlagRequest request, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new SaveModuleFlagCommand(moduleKey, request), cancellationToken).ConfigureAwait(false));
}
