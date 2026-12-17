using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.ReferenceData;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.SharedKernel.Features.ControlPlane;

namespace LS.Application.Features.IAM.Menus;

/// <summary>The checks shared by every way of saving a menu. Each returns a message for the person, or null when all is well.</summary>
internal static class MenuEntryValidation
{
    private const int MaxDepth = 64;

    /// <param name="referenceData">The choices the workspace has.</param>
    /// <param name="policy">The permissions the workspace can use.</param>
    /// <param name="current">The entry being changed, or null for a new one. It may keep values that are no longer offered.</param>
    /// <param name="placement">Where the entry is shown.</param>
    /// <param name="icon">The icon of the entry.</param>
    /// <param name="url">The page to check, or null for a built-in entry, whose page never changes.</param>
    /// <param name="requiredPermissionKey">The permission a person needs to see the entry.</param>
    /// <param name="defaultPlacement">The place a built-in entry comes from, which it can always return to.</param>
    /// <param name="cancellationToken">Stops the reads.</param>
    public static async Task<string?> ValidateAsync(
        IWorkspaceReferenceData referenceData,
        IEffectiveModulePolicy policy,
        MenuItem? current,
        string placement,
        string icon,
        string? url,
        string? requiredPermissionKey,
        string? defaultPlacement,
        CancellationToken cancellationToken)
    {
        if (!Same(placement, current?.Placement) && !Same(placement, defaultPlacement)
            && !await referenceData.ContainsAsync(ReferenceCatalogTypes.MenuPlacements, placement, null, cancellationToken).ConfigureAwait(false))
        {
            return $"Menu placement '{placement}' is not registered.";
        }

        if (!Same(icon, current?.Icon)
            && !await referenceData.ContainsAsync(ReferenceCatalogTypes.MenuIcons, icon, null, cancellationToken).ConfigureAwait(false))
        {
            return $"Menu icon '{icon}' is not registered.";
        }

        if (!string.IsNullOrWhiteSpace(url) && !(Same(url, current?.Url) && Same(placement, current?.Placement))
            && !(await referenceData.ListAsync(ReferenceCatalogTypes.MenuRoutes, cancellationToken).ConfigureAwait(false))
                .Any(route => route.IsActive && Same(route.Url, url) && Same(route.ParentKey, placement)))
        {
            return $"Menu route '{url}' is not registered for placement '{placement}'.";
        }

        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(url) && !Same(url, current?.Url) && !access.PageModuleEnabled(url.Trim()))
        {
            return $"The module of page '{url}' is not enabled.";
        }

        // An entry keeps its permission while that permission's module is off; only a new one must work now.
        if (string.IsNullOrWhiteSpace(requiredPermissionKey) || Same(requiredPermissionKey, current?.RequiredPermissionKey))
        {
            return null;
        }

        var key = requiredPermissionKey.Trim();

        return PlatformPermissions.IsDefined(key) || (access.PermissionRegistered(key) && access.PermissionAvailable(key))
            ? null
            : $"Required permission '{requiredPermissionKey}' is not registered, or its module is not enabled.";
    }

    /// <summary>
    /// A new parent must be in the same place. An entry may keep the parent it has: the pages inside Admin, for example, are
    /// shown in the Admin Center while Admin itself is in the sidebar.
    /// </summary>
    public static string? ValidateParent(
        IReadOnlyList<ResolvedNavigationItem> navigation, MenuItem? current, Guid? parentId, Guid? departmentId, string placement)
    {
        if (parentId is not { } id
            || (current is not null && current.ParentId == id && current.DepartmentId == departmentId && Same(current.Placement, placement)))
        {
            return null;
        }

        if (current?.Id == id)
        {
            return "A menu cannot be its own parent.";
        }

        var rows = navigation.ToDictionary(row => row.Menu.Id);
        if (!rows.TryGetValue(id, out var parent) || !parent.Available)
        {
            return "Parent menu not found.";
        }

        if (!Same(parent.Menu.Placement, placement) || parent.Menu.DepartmentId != departmentId)
        {
            return "Parent menu must use the same placement and department scope.";
        }

        var seen = new HashSet<Guid>();
        for (var ancestor = parent; ancestor is not null; ancestor = ancestor.Menu.ParentId is { } next ? rows.GetValueOrDefault(next) : null)
        {
            if (ancestor.Menu.Id == current?.Id || !seen.Add(ancestor.Menu.Id) || seen.Count >= MaxDepth)
            {
                return "A menu cannot be placed inside one of its own child menus.";
            }
        }

        return null;
    }

    private static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
}
