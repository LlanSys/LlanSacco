namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

/// <summary>Sets a flag for the platform (an empty <paramref name="TenantId"/>) or for one workspace.</summary>
/// <param name="UseDefault">Removes the workspace's own setting, so the platform default applies again.</param>
public sealed record SaveModuleFlagRequest(Guid TenantId, string Key, string Name, bool IsEnabled, bool UseDefault = false);
