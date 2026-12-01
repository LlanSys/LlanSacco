namespace LS.SharedKernel.Features.ControlPlane.Staff;

public sealed record PlatformStaffResponse(
    string UserId, string Email, string FirstName, string LastName, bool IsActive, bool MfaEnrolled, IReadOnlyList<string> Permissions);
