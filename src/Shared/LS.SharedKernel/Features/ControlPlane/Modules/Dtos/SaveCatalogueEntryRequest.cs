namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

/// <summary>
/// A change to a catalogue entry. Its key, kind and path never change, because the code relies on them. A page uses the
/// navigation values and a role template the permission keys; the other values are ignored.
/// </summary>
public sealed record SaveCatalogueEntryRequest(
    string Title,
    string Description,
    bool IsActive,
    int ExpectedVersion,
    string? FeatureFlag = null,
    string Icon = "Menu",
    string Placement = "Sidebar",
    int DisplayOrder = 0,
    bool ShowInNavigation = true,
    IReadOnlyList<string>? PermissionKeys = null,
    IReadOnlyList<string>? OptionalPermissionKeys = null);
