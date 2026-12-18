namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

/// <summary>
/// A page, permission or role template of a module. <paramref name="OptionalPermissionKeys"/> are the permissions a role
/// template gives only while their module is available.
/// </summary>
public sealed record CatalogueEntryResponse(
    Guid Id,
    string ModuleKey,
    string Key,
    string Kind,
    string Title,
    string Description,
    string Path,
    string Icon,
    string Placement,
    int DisplayOrder,
    bool ShowInNavigation,
    IReadOnlyList<string> PermissionKeys,
    IReadOnlyList<string> OptionalPermissionKeys,
    string? FeatureFlag,
    bool IsActive,
    int Version);
