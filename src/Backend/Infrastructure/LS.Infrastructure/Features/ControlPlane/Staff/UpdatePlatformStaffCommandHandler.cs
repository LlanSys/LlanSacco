using LS.Application.Features.ControlPlane.Staff.Commands;
using LS.Application.Features.ControlPlane.Staff.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Staff;
using MediatR;

namespace LS.Infrastructure.Features.ControlPlane.Staff;

internal sealed class UpdatePlatformStaffCommandHandler(IPlatformStaffService staff)
    : IRequestHandler<UpdatePlatformStaffCommand, AppResponse<PlatformStaffResponse>>
{
    public Task<AppResponse<PlatformStaffResponse>> Handle(UpdatePlatformStaffCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return staff.UpdateAsync(request.UserId, request.Request, cancellationToken);
    }
}