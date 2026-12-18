namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

/// <summary>
/// A role linked to a template. <paramref name="AppliedVersion"/> is 0 when the template was never applied to it.
/// <paramref name="MissingPermissions"/> are what applying the template now would add.
/// </summary>
public sealed record RoleTemplateUseResponse(string RoleName, int AppliedVersion, IReadOnlyList<string> MissingPermissions);
