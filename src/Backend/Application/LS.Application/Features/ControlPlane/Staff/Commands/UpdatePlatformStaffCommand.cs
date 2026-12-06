using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Staff;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.ControlPlane.Staff.Commands;

/// <summary>Replaces a platform staff member's platform permissions, with a recorded reason.</summary>
// No cache invalidation: Writes platform permission claims and audit rows; authority and staff reads are not cached and are re-read on every request.
public sealed record UpdatePlatformStaffCommand(string UserId, UpdatePlatformStaffRequest Request) : IRequest<AppResponse<PlatformStaffResponse>>, INoCacheInvalidation;
