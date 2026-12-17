using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Domain.Features.ControlPlane.Modules.Entities;

/// <summary>A page, permission or role template that a module provides. All of its keys are stored lowercase.</summary>
public sealed class ModuleCatalogueEntry : IAuditable
{
    private string _moduleKey = string.Empty;
    private string _key = string.Empty;
    private string? _parentKey;
    private string? _featureFlag;
    private string[] _permissionKeys = [];
    private string[] _optionalPermissionKeys = [];

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string ModuleKey { get => _moduleKey; set => _moduleKey = ModuleKeys.Normalize(value); }
    public required string Key { get => _key; set => _key = ModuleKeys.Normalize(value); }
    public required string Title { get; set; }

    /// <summary>What a page is for, shown under its title. Empty for permissions and role templates.</summary>
    public string Description { get; set; } = string.Empty;

    public ModuleCatalogueKind Kind { get; set; }
    public string Path { get; set; } = string.Empty;
    public string? ParentKey { get => _parentKey; set => _parentKey = ModuleKeys.NormalizeOptional(value); }
    public string Icon { get; set; } = "Menu";
    public string Placement { get; set; } = "Sidebar";
    public int DisplayOrder { get; set; }
    public bool ShowInNavigation { get; set; } = true;
    public string[] PermissionKeys { get => _permissionKeys; set => _permissionKeys = PermissionKeySet.Normalize(value); }

    /// <summary>
    /// For a role template: permissions of any module, granted only while their module is available. A template works
    /// without them; <see cref="PermissionKeys"/> are the ones it cannot work without.
    /// </summary>
    public string[] OptionalPermissionKeys
    {
        get => _optionalPermissionKeys;
        set => _optionalPermissionKeys = PermissionKeySet.Normalize(value);
    }

    public string[] RoleNames { get; set; } = [];
    public string? FeatureFlag { get => _featureFlag; set => _featureFlag = ModuleKeys.NormalizeOptional(value); }
    public bool IsActive { get; set; } = true;
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
