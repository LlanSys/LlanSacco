using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Staff;

namespace LS.Application.Features.ControlPlane.Staff.Contracts;

/// <summary>Platform staff are host-tenant users holding direct platform permissions.</summary>
public interface IPlatformStaffService
{
    Task<AppResponse<IReadOnlyList<PlatformStaffResponse>>> ListAsync(CancellationToken cancellationToken);

    Task<AppResponse<IReadOnlyList<PlatformStaffChangeResponse>>> HistoryAsync(string userId, CancellationToken cancellationToken);

    Task<AppResponse<PlatformStaffResponse>> UpdateAsync(string userId, UpdatePlatformStaffRequest request, CancellationToken cancellationToken);

    Task<AppResponse<PlatformStaffResponse>> InviteAsync(InvitePlatformStaffRequest request, CancellationToken cancellationToken);
}
