using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Staff;
using MediatR;

namespace LS.Application.Features.ControlPlane.Staff.Commands;

/// <summary>Replaces a platform staff member's platform permissions, with a recorded reason.</summary>
public sealed record UpdatePlatformStaffCommand(string UserId, UpdatePlatformStaffRequest Request) : IRequest<AppResponse<PlatformStaffResponse>>;
