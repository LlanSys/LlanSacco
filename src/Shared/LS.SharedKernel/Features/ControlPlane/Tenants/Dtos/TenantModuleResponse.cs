namespace LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

/// <summary>
/// One module for one workspace. <paramref name="Problem"/> says why it does not work, or why it cannot be enabled now.
/// </summary>
public sealed record TenantModuleResponse(
    string Key,
    string Name,
    string Description,
    IReadOnlyList<string> Dependencies,
    bool IsEssential,
    TenantModuleState State,
    DateTimeOffset? ExpiresAt,
    string? Problem);
