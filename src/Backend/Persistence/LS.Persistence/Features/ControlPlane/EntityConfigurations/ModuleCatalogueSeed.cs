using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.Domain.Features.IAM.Permissions.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.IAM.Menus.Seeds;
using LS.Persistence.Features.IAM.Permissions.Seeds;

namespace LS.Persistence.Features.ControlPlane.EntityConfigurations;

/// <summary>
/// The pages, permissions and role templates each module provides. Pages and permissions come from the menu and permission
/// seeds, so they cannot drift apart; the SACCO job roles come from <see cref="RoleTemplateSeed"/>.
/// Control Panel pages and <c>control_plane.*</c> permissions belong to the platform, not to a module, and are left out.
/// </summary>
internal static class ModuleCatalogueSeed
{
    private const string ControlPanelPath = "/control-panel";
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    internal static IReadOnlyList<ModuleCatalogueEntry> Items
    {
        get
        {
            var menus = MenuItemSeed.Items.Where(menu => !menu.Url.StartsWith(ControlPanelPath, StringComparison.OrdinalIgnoreCase)).ToArray();
            var keys = menus.ToDictionary(menu => menu.Id, menu => menu.Key);
            var permissions = PermissionSeed.Items.Where(permission => permission.ModuleKey is not null).Select(ToEntry).ToArray();

            return
            [
                .. menus.Select(menu => ToEntry(menu, menu.ParentId is { } parent ? keys[parent] : null)),
                .. permissions,
                .. RoleTemplateSeed.Items,
                new ModuleCatalogueEntry
                {
                    Id = Guid.Parse("01a27b72-0e2f-7af9-a13b-0fee85f3cadb"),
                    ModuleKey = "iam",
                    Key = "iam-administrator",
                    Title = "Tenant Administrator",
                    Kind = ModuleCatalogueKind.RoleTemplate,
                    ShowInNavigation = false,
                    PermissionKeys = [.. permissions.Where(entry => entry.ModuleKey == "iam").Select(entry => entry.Key)],
                    CreatedBy = ICurrentActorProvider.SystemActor,
                    CreatedAt = SeedCreatedAt
                }
            ];
        }
    }

    private static ModuleCatalogueEntry ToEntry(MenuItem menu, string? parentKey) => new()
    {
        Id = menu.Id,
        ModuleKey = PageModule(menu.Url),
        Key = menu.Key,
        Title = menu.Title,
        Description = menu.Description,
        Kind = ModuleCatalogueKind.Page,
        Path = menu.Url,
        ParentKey = parentKey,
        Icon = menu.Icon,
        Placement = menu.Placement,
        DisplayOrder = menu.DisplayOrder,
        PermissionKeys = menu.RequiredPermissionKey is { } permission ? [permission] : [],
        CreatedBy = ICurrentActorProvider.SystemActor,
        CreatedAt = SeedCreatedAt
    };

    private static ModuleCatalogueEntry ToEntry(Permission permission) => new()
    {
        Id = permission.Id,
        ModuleKey = permission.ModuleKey!,
        Key = permission.Key,
        Title = permission.Description,
        Kind = ModuleCatalogueKind.Permission,
        ShowInNavigation = false,
        CreatedBy = ICurrentActorProvider.SystemActor,
        CreatedAt = SeedCreatedAt
    };

    // Persistence cannot see DeployedModuleManifest. ModuleSeedTests_PostgreSql checks that the two agree.
    private static string PageModule(string url) => url switch
    {
        "/dashboard" or "/admin" or "/admin/branches" or "/admin/org-settings" => "core",
        "/admin/menus" or "/admin/iam" or "/admin/sign-in" or "/admin/access-catalog" => "iam",
        "/admin/departments" or "/admin/employees" => "hr",
        "/features/payments" => "payments",
        _ => url.Split('/')[1] switch
        {
            "accounting" => "accounting",
            "banking" => "banking",
            "checkoff" => "checkoff",
            "hr" => "hr",
            "loans" => "loans",
            "membership" => "membership",
            _ => throw new InvalidOperationException($"Page '{url}' has no module. Add it here and to DeployedModuleManifest.")
        }
    };
}
