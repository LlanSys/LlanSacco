using LS.Domain.Features.ControlPlane.Modules.Entities;

namespace LS.Application.Features.ControlPlane.Modules;

/// <summary>What a role template gives a role now, and what it gives later.</summary>
public static class RoleTemplateGrant
{
    /// <summary>
    /// The required permissions with the optional ones that work now, and the optional ones that wait for their module.
    /// </summary>
    public static (string[] Available, string[] Pending) Split(ModuleCatalogueEntry template, EffectiveModuleAccess access)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(access);

        var optional = template.OptionalPermissionKeys.Except(template.PermissionKeys, StringComparer.OrdinalIgnoreCase)
            .ToLookup(key => access.PermissionRegistered(key) && access.PermissionAvailable(key));

        return ([.. template.PermissionKeys, .. optional[true]], [.. optional[false]]);
    }
}
