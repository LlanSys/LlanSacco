using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.ControlPlane.Staff.Commands;
using LS.Application.Features.ControlPlane.Staff.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Staff;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.ControlPlane.Staff.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Authorize]
[Route("api/v{version:apiVersion}/control-plane/staff")]
public sealed class PlatformStaffController(IPlatformStaffService staff, ISender sender) : BaseController
{
    [HttpGet]
    [RequirePermission(PlatformPermissions.ViewPlatformStaff)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => HandleResponse(await staff.ListAsync(cancellationToken).ConfigureAwait(false));

    [HttpGet("profiles")]
    [RequirePermission(PlatformPermissions.ViewPlatformStaff)]
    public IActionResult Profiles() => HandleResponse(AppResponses.Success(PlatformStaffProfiles.All));

    [HttpGet("{userId}/history")]
    [RequirePermission(PlatformPermissions.ViewPlatformStaff)]
    public async Task<IActionResult> History(string userId, CancellationToken cancellationToken)
        => HandleResponse(await staff.HistoryAsync(userId, cancellationToken).ConfigureAwait(false));

    [HttpPut("{userId}")]
    [RequirePermission(PlatformPermissions.ManagePlatformStaff)]
    public async Task<IActionResult> Update(string userId, UpdatePlatformStaffRequest request, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new UpdatePlatformStaffCommand(userId, request), cancellationToken).ConfigureAwait(false));

    [HttpPost("invitations")]
    [RequirePermission(PlatformPermissions.ManagePlatformStaff)]
    public async Task<IActionResult> Invite(InvitePlatformStaffRequest request, CancellationToken cancellationToken)
        => HandleResponse(await sender.Send(new InvitePlatformStaffCommand(request), cancellationToken).ConfigureAwait(false));
}