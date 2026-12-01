namespace LS.SharedKernel.Features.ControlPlane.Staff;

/// <summary>A named bundle of platform permissions for a common staff job.</summary>
public sealed record PlatformStaffProfileResponse(string Key, string Name, string Description, IReadOnlyList<string> Permissions);
