using LS.SharedKernel.Features.ControlPlane;
using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.IAM.Menus.Commands;
using LS.Application.Features.IAM.Menus.Queries;
using LS.Application.Features.IAM.Permissions.Commands;
using LS.Application.Features.IAM.Permissions.Queries;
using LS.Application.Features.IAM.ReferenceData.Commands;
using LS.Application.Features.IAM.ReferenceData.Queries;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Queries;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using LS.SharedKernel.Features.IAM.Menus.Dtos;
using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using LS.SharedKernel.Features.IAM.Users;

namespace LS.Api.Features.IAM.Users.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/iam/admin")]
[ApiController]
[Authorize]
public sealed class IamAdminController(ISender sender) : BaseController
{
    [HttpGet("users")]
    [RequirePermission("users.view")]
    public async Task<IActionResult> GetUsers([FromQuery] AdminUserSearchRequest request)
        => HandleResponse(await sender.Send(new GetAdminUsersQuery(request)).ConfigureAwait(false));

    [HttpPost("users")]
    [RequirePermission("users.create")]
    public async Task<IActionResult> CreateUser(CreateAppUserRequest request)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new CreateAppUserCommand(request, userId)).ConfigureAwait(false));
    }

    [HttpPut("users/{userId}")]
    [RequirePermission("users.edit")]
    public async Task<IActionResult> UpdateUser(string userId, UpdateAdminUserRequest request)
    {
        var updatedBy = GetActorId();
        return HandleResponse(await sender.Send(new UpdateAdminUserCommand(userId, request, updatedBy)).ConfigureAwait(false));
    }

    [HttpPatch("users/{userId}/deactivate")]
    [RequirePermission("users.deactivate")]
    public async Task<IActionResult> DeactivateUser(string userId, DeactivateUserRequest request)
    {
        var deactivatedBy = GetActorId();
        return HandleResponse(await sender.Send(new DeactivateAdminUserCommand(userId, request, deactivatedBy)).ConfigureAwait(false));
    }

    [HttpGet("users/{userId}/roles")]
    [RequirePermission("users.manage_roles")]
    public async Task<IActionResult> GetUserRoles(string userId)
    {
        var requestedBy = GetActorId();
        return HandleResponse(await sender.Send(new GetUserRolesQuery(userId, requestedBy)).ConfigureAwait(false));
    }

    [HttpPut("users/{userId}/roles")]
    [RequirePermission("users.manage_roles")]
    public async Task<IActionResult> UpdateUserRoles(string userId, UpdateUserRolesRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var updatedBy = GetActorId();
        return HandleResponse(await sender.Send(new UpdateUserRolesCommand(userId, request, updatedBy)).ConfigureAwait(false));
    }

    [HttpGet("users/{userId}/permissions")]
    [RequirePermission("users.manage_permissions")]
    public async Task<IActionResult> GetUserPermissions(string userId)
    {
        var requestedBy = GetActorId();
        return HandleResponse(await sender.Send(new GetUserPermissionsQuery(userId, requestedBy)).ConfigureAwait(false));
    }

    [HttpPut("users/{userId}/permissions")]
    [RequirePermission("users.manage_permissions")]
    public async Task<IActionResult> UpdateUserPermissions(string userId, UpdateUserPermissionsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var updatedBy = GetActorId();
        return HandleResponse(await sender.Send(new UpdateUserPermissionsCommand(userId, request, updatedBy)).ConfigureAwait(false));
    }

    [HttpGet("roles")]
    [RequirePermission("roles.view")]
    public async Task<IActionResult> GetRoles()
        => HandleResponse(await sender.Send(new GetAdminRolesQuery()).ConfigureAwait(false));

    [HttpPost("roles")]
    [RequirePermission("roles.create")]
    public async Task<IActionResult> CreateRole(CreateRoleRequest request)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new CreateRoleCommand(request, userId)).ConfigureAwait(false));
    }

    [HttpGet("role-templates")]
    [RequirePermission("roles.view")]
    public async Task<IActionResult> GetRoleTemplates(CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new GetRoleTemplatesQuery(), cancellationToken).ConfigureAwait(false));

    [HttpPost("roles/apply-template")]
    [RequirePermission("roles.create")]
    [RequirePermission("roles.manage_permissions")]
    public async Task<IActionResult> ApplyRoleTemplate(ApplyRoleTemplateRequest request, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new ApplyRoleTemplateCommand(request), cancellationToken).ConfigureAwait(false));

    [HttpPut("roles/{roleId}")]
    [RequirePermission("roles.edit")]
    public async Task<IActionResult> UpdateRole(string roleId, UpdateRoleRequest request)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new UpdateRoleCommand(roleId, request, userId)).ConfigureAwait(false));
    }

    [HttpDelete("roles/{roleId}")]
    [RequirePermission("roles.delete")]
    public async Task<IActionResult> DeleteRole(string roleId)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new DeleteRoleCommand(roleId, userId)).ConfigureAwait(false));
    }

    [HttpPost("employees/{employeeId:guid}/grant-access")]
    [RequirePermission("users.create")]
    [RequireModule("hr")]
    public async Task<IActionResult> GrantEmployeeSystemAccess(Guid employeeId, GrantEmployeeSystemAccessRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new GrantEmployeeSystemAccessCommand(employeeId, request.Roles, userId)).ConfigureAwait(false));
    }

    // Also works without HR: access can always be taken away.
    [HttpPatch("employees/{employeeId:guid}/revoke-access")]
    [RequirePermission("users.deactivate")]
    public async Task<IActionResult> RevokeEmployeeSystemAccess(Guid employeeId, DeactivateUserRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new RevokeEmployeeSystemAccessCommand(employeeId, request, userId)).ConfigureAwait(false));
    }

    [HttpGet("roles/{roleId}/permissions")]
    [RequirePermission("roles.manage_permissions")]
    public async Task<IActionResult> GetRolePermissions(string roleId)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new GetRolePermissionsQuery(roleId, userId)).ConfigureAwait(false));
    }

    [HttpPut("roles/{roleId}/permissions")]
    [RequirePermission("roles.manage_permissions")]
    public async Task<IActionResult> UpdateRolePermissions(string roleId, UpdateRolePermissionsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new UpdateRolePermissionsCommand(roleId, request, userId)).ConfigureAwait(false));
    }

    [HttpGet("permissions")]
    [RequirePermission("roles.manage_permissions")]
    public async Task<IActionResult> SearchPermissions([FromQuery] PermissionSearchRequest request)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new SearchPermissionsQuery(request, userId)).ConfigureAwait(false));
    }

    [HttpGet("reference-data")]
    [RequirePermission("menus.view")]
    public async Task<IActionResult> GetReferenceData()
        => HandleResponse(await sender.Send(new GetIamReferenceDataQuery()).ConfigureAwait(false));

    [HttpGet("reference-catalogs/{catalogType}")]
    [RequirePermission("menus.view")]
    public async Task<IActionResult> GetReferenceCatalog(string catalogType)
        => HandleResponse(await sender.Send(new GetReferenceCatalogQuery(catalogType)).ConfigureAwait(false));

    [HttpPost("reference-catalogs/{catalogType}")]
    [RequirePermission("menus.create")]
    public async Task<IActionResult> CreateReferenceCatalogItem(string catalogType, ReferenceCatalogItemRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new CreateReferenceCatalogItemCommand(catalogType, request, userId)).ConfigureAwait(false));
    }

    [HttpPut("reference-catalogs/{catalogType}/{id:guid}")]
    [RequirePermission("menus.edit")]
    public async Task<IActionResult> UpdateReferenceCatalogItem(string catalogType, Guid id, ReferenceCatalogItemRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new UpdateReferenceCatalogItemCommand(catalogType, id, request, userId)).ConfigureAwait(false));
    }

    [HttpDelete("reference-catalogs/{catalogType}/{id:guid}")]
    [RequirePermission("menus.delete")]
    public async Task<IActionResult> DeleteReferenceCatalogItem(string catalogType, Guid id)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new DeleteReferenceCatalogItemCommand(catalogType, id, userId)).ConfigureAwait(false));
    }

    [HttpGet("permissions/{permissionId:guid}")]
    [RequirePermission("roles.manage_permissions")]
    public async Task<IActionResult> GetPermissionById(Guid permissionId)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new GetPermissionByIdQuery(permissionId, userId)).ConfigureAwait(false));
    }

    [HttpPost("permissions")]
    [RequirePermission("roles.manage_permissions")]
    public async Task<IActionResult> CreatePermission(CreatePermissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new CreatePermissionCommand(request, userId)).ConfigureAwait(false));
    }

    [HttpPut("permissions/{permissionId:guid}")]
    [RequirePermission("roles.manage_permissions")]
    public async Task<IActionResult> UpdatePermission(Guid permissionId, UpdatePermissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new UpdatePermissionCommand(permissionId, request with { Id = permissionId }, userId)).ConfigureAwait(false));
    }

    [HttpDelete("permissions/{permissionId:guid}")]
    [RequirePermission("roles.manage_permissions")]
    public async Task<IActionResult> DeletePermission(Guid permissionId)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new DeletePermissionCommand(permissionId, userId)).ConfigureAwait(false));
    }

    [HttpGet("menus")]
    [RequirePermission("menus.view")]
    public async Task<IActionResult> SearchMenus([FromQuery] MenuSearchRequest request)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new SearchMenusQuery(request, userId)).ConfigureAwait(false));
    }

    [HttpGet("menus/navigation/{placement}")]
    public async Task<IActionResult> GetNavigationMenus(string placement)
    {
        var userId = GetActorId();
        var permissionKeys = User.Claims
            .Where(static claim => claim.Type == "permission")
            .Select(static claim => claim.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        // Platform permissions only count for staff who can actually open the control panel (MFA-enrolled).
        if (!PlatformAccess.CanOpenControlPanel(User))
        {
            permissionKeys.RemoveAll(static key => key.StartsWith("control_plane.", StringComparison.OrdinalIgnoreCase));
        }

        return HandleResponse(await sender.Send(new GetNavigationMenusQuery(placement, permissionKeys, userId)).ConfigureAwait(false));
    }

    [HttpGet("menus/{menuId:guid}")]
    [RequirePermission("menus.view")]
    public async Task<IActionResult> GetMenuById(Guid menuId)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new GetMenuByIdQuery(menuId, userId)).ConfigureAwait(false));
    }

    [HttpPost("menus")]
    [RequirePermission("menus.create")]
    public async Task<IActionResult> CreateMenu(CreateMenuRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new CreateMenuCommand(request, userId)).ConfigureAwait(false));
    }

    [HttpPut("menus/{menuId:guid}")]
    [RequirePermission("menus.edit")]
    public async Task<IActionResult> UpdateMenu(Guid menuId, UpdateMenuRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = GetActorId();
        return HandleResponse(await sender.Send(new UpdateMenuCommand(menuId, request with { Id = menuId }, userId)).ConfigureAwait(false));
    }

    [HttpPost("menus/{menuId:guid}/reset")]
    [RequirePermission("menus.edit")]
    public async Task<IActionResult> ResetMenu(Guid menuId)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new ResetMenuCommand(menuId, userId)).ConfigureAwait(false));
    }

    [HttpDelete("menus/{menuId:guid}")]
    [RequirePermission("menus.delete")]
    public async Task<IActionResult> DeleteMenu(Guid menuId)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new DeleteMenuCommand(menuId, userId)).ConfigureAwait(false));
    }

    [HttpGet("user-devices")]
    [RequirePermission("users.view")]
    public async Task<IActionResult> GetUserDevices()
        => HandleResponse(await sender.Send(new GetAdminUserDevicesQuery()).ConfigureAwait(false));

    [HttpPatch("user-devices/{deviceId:guid}/revoke")]
    [RequirePermission("users.deactivate")]
    public async Task<IActionResult> RevokeUserDevice(Guid deviceId, RevokeUserDeviceRequest request)
    {
        var userId = GetActorId();
        return HandleResponse(await sender.Send(new RevokeUserDeviceCommand(deviceId, request, userId)).ConfigureAwait(false));
    }

    private string GetActorId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new UnauthorizedAccessException("Authenticated user id was not found.");
        }

        return userId;
    }
}
