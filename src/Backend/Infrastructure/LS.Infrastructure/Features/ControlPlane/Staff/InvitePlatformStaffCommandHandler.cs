using LS.Application.Features.ControlPlane.Staff.Commands;
using LS.Application.Features.ControlPlane.Staff.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Staff;
using MediatR;

namespace LS.Infrastructure.Features.ControlPlane.Staff;

internal sealed class InvitePlatformStaffCommandHandler(IPlatformStaffService staff)
    : IRequestHandler<InvitePlatformStaffCommand, AppResponse<PlatformStaffResponse>>
{
    public Task<AppResponse<PlatformStaffResponse>> Handle(InvitePlatformStaffCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return staff.InviteAsync(request.Request, cancellationToken);
    }
}