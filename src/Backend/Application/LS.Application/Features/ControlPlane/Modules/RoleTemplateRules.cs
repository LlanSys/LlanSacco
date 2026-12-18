using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Users.Enums;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.IAM.Users;

namespace LS.Application.Features.ControlPlane.Modules;

/// <summary>What an operator may put in a role template.</summary>
internal static class RoleTemplateRules
{
    /// <summary>The reason the template cannot be saved, or null when it can. Keys are normalized.</summary>
    public static string? FindProblem(
        ModuleDefinition module,
        IReadOnlyCollection<ModuleCatalogueEntry> catalogue,
        Guid? templateId,
        string title,
        IReadOnlyCollection<string> required,
        IReadOnlyCollection<string> optional)
    {
        // Each workspace gets a role with the template's title.
        if (RoleAccessRules.IsProtectedRole(title) || string.Equals(title, Roles.Member.ToDisplayString(), StringComparison.OrdinalIgnoreCase))
        {
            return "This name belongs to a built-in role. Choose a different name.";
        }

        if (catalogue.Any(entry => entry.Kind == ModuleCatalogueKind.RoleTemplate && entry.Id != templateId
            && string.Equals(entry.Title, title, StringComparison.OrdinalIgnoreCase)))
        {
            return "Another role template has this name. Choose a different name.";
        }

        // Only catalogue permissions pass, and the catalogue never holds platform permissions.
        var permissions = catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Permission && entry.IsActive)
            .ToDictionary(entry => entry.Key, StringComparer.Ordinal);

        if (required.Any(key => !permissions.TryGetValue(key, out var permission)
            || (permission.ModuleKey != module.Key && !module.DependencyKeys.Contains(permission.ModuleKey, StringComparer.Ordinal))))
        {
            return "Permissions must be active and belong to this module or one it needs. Add others as optional permissions.";
        }

        if (optional.Any(key => !permissions.ContainsKey(key)))
        {
            return "Optional permissions must be active.";
        }

        return SeparatedDuties.FindConflicts(required.Concat(optional)) is [var (prepares, approves), ..]
            ? $"One role can't have both \"{permissions[prepares].Title.TrimEnd('.')}\" and \"{permissions[approves].Title.TrimEnd('.')}\"."
            : null;
    }
}
