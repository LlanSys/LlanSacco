using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Staff;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.ControlPlane.Staff.Commands;

/// <summary>Invites a person as platform staff with an initial set of platform permissions.</summary>
// No cache invalidation: Writes platform permission claims and audit rows; authority and staff reads are not cached and are re-read on every request.
public sealed record InvitePlatformStaffCommand(InvitePlatformStaffRequest Request) : IRequest<AppResponse<PlatformStaffResponse>>, INoCacheInvalidation;
