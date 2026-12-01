namespace LS.SharedKernel.Features.ControlPlane.Staff;

public sealed record InvitePlatformStaffRequest(
    string Email, string FirstName, string LastName, IReadOnlyList<string> Permissions, string Reason);
