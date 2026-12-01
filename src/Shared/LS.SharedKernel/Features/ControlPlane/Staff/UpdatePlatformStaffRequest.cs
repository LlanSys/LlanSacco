namespace LS.SharedKernel.Features.ControlPlane.Staff;

/// <summary>The complete set of platform permissions a staff member should hold, and why.</summary>
public sealed record UpdatePlatformStaffRequest(IReadOnlyList<string> Permissions, string Reason);
