using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Staff;
using MediatR;

namespace LS.Application.Features.ControlPlane.Staff.Commands;

/// <summary>Invites a person as platform staff with an initial set of platform permissions.</summary>
public sealed record InvitePlatformStaffCommand(InvitePlatformStaffRequest Request) : IRequest<AppResponse<PlatformStaffResponse>>;
