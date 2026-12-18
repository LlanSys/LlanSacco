namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

/// <summary><paramref name="TenantId"/> is empty for the platform default, or the workspace whose own setting this is.</summary>
public sealed record ModuleFlagResponse(Guid TenantId, string? WorkspaceName, string Key, string Name, bool IsEnabled);
