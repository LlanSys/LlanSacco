using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.IAM.Menus.Entities;

/// <summary>How one workspace shows a page in its navigation, in place of the module catalogue's defaults.</summary>
public sealed class NavigationOverride : BaseEntity, ISoftDeletable
{
    private string _pageKey = string.Empty;
    private string[] _permissionKeys = [];

    public required string PageKey { get => _pageKey; set => _pageKey = ModuleKeys.Normalize(value); }
    public required string Title { get; set; }
    public string Icon { get; set; } = "Menu";
    public string Placement { get; set; } = "Sidebar";
    public Guid? ParentId { get; set; }
    public int DisplayOrder { get; set; }
    public bool UsePlatformDefaults { get; set; }
    public bool IsActive { get; set; } = true;
    public string[] RoleNames { get; set; } = [];
    public string[] PermissionKeys { get => _permissionKeys; set => _permissionKeys = [.. value.Select(ModuleKeys.Normalize)]; }
    public int Version { get; set; } = 1;
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    /// <summary>Starts a new version, so that a person who still sees the old one cannot overwrite this change.</summary>
    public void MarkChanged(string changedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(changedBy);

        Version++;
        SetUpdatedInfo(changedBy);
    }

    public void MarkAsDeleted(string deletedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deletedBy);

        IsDeleted = true;
        DeletedAt = DateTimeOffset.UtcNow;
        DeletedBy = deletedBy;
    }
}
