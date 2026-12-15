using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Shared.Branches.Commands;
using LS.Application.Features.Shared.Branches.Queries;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Shared.Branches.Controllers;

/// <summary>Branches of the current workspace, and the staff assigned to them.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/shared/branches")]
[ApiController]
[Authorize]
public sealed class BranchesController(ISender sender) : BaseController
{
    [HttpGet]
    [RequirePermission("branches.view")]
    [ProducesResponseType(typeof(AppResponse<IReadOnlyList<BranchResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBranches([FromQuery] bool includeInactive, CancellationToken ct)
    {
        var response = await sender.Send(new GetBranchesQuery(includeInactive), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost]
    [RequirePermission("branches.manage")]
    [ProducesResponseType(typeof(AppResponse<BranchResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<BranchResponse>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateBranch([FromBody] SaveBranchRequest request, CancellationToken ct)
    {
        var response = await sender.Send(new CreateBranchCommand(request), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPut("{id:guid}")]
    [RequirePermission("branches.manage")]
    [ProducesResponseType(typeof(AppResponse<BranchResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<BranchResponse>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateBranch(Guid id, [FromBody] SaveBranchRequest request, CancellationToken ct)
    {
        var response = await sender.Send(new UpdateBranchCommand(id, request), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("{id:guid}/deactivate")]
    [RequirePermission("branches.manage")]
    [ProducesResponseType(typeof(AppResponse<BranchResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeactivateBranch(Guid id, CancellationToken ct)
    {
        var response = await sender.Send(new SetBranchActiveCommand(id, false), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("{id:guid}/reactivate")]
    [RequirePermission("branches.manage")]
    [ProducesResponseType(typeof(AppResponse<BranchResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReactivateBranch(Guid id, CancellationToken ct)
    {
        var response = await sender.Send(new SetBranchActiveCommand(id, true), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("{id:guid}/head-office")]
    [RequirePermission("branches.manage")]
    [ProducesResponseType(typeof(AppResponse<BranchResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<BranchResponse>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MakeHeadOffice(Guid id, CancellationToken ct)
    {
        var response = await sender.Send(new MakeHeadOfficeCommand(id), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpGet("staff/{userId}")]
    [RequirePermission("branches.view")]
    [ProducesResponseType(typeof(AppResponse<StaffBranchesResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStaffBranches(string userId, CancellationToken ct)
    {
        var response = await sender.Send(new GetStaffBranchesQuery(userId), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("staff/{userId}")]
    [RequirePermission("branches.manage")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignStaffBranch(string userId, [FromBody] AssignStaffBranchRequest request, CancellationToken ct)
    {
        var response = await sender.Send(new AssignStaffBranchCommand(userId, request), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpDelete("staff/{userId}/{branchId:guid}")]
    [RequirePermission("branches.manage")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UnassignStaffBranch(string userId, Guid branchId, CancellationToken ct)
    {
        var response = await sender.Send(new UnassignStaffBranchCommand(userId, branchId), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("staff/{userId}/{branchId:guid}/primary")]
    [RequirePermission("branches.manage")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SetPrimaryStaffBranch(string userId, Guid branchId, CancellationToken ct)
    {
        var response = await sender.Send(new SetPrimaryStaffBranchCommand(userId, branchId), ct).ConfigureAwait(false);
        return HandleResponse(response);
    }
}
