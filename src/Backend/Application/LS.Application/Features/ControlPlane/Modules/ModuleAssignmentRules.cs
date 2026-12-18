using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Shared;

namespace LS.Application.Features.ControlPlane.Modules;

/// <summary>Whether an operator may give a workspace a module, or take one away.</summary>
public static class ModuleAssignmentRules
{
    /// <summary>The reason the module cannot be enabled, or null when it can.</summary>
    public static string? FindEnableProblem(
        IReadOnlyCollection<ModuleDefinition> definitions,
        IReadOnlyCollection<TenantModule> assignments,
        string moduleKey,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(assignments);

        var key = ModuleKeys.Normalize(moduleKey);
        var definition = definitions.FirstOrDefault(module => module.Key == key);

        if (definition is not { IsActive: true, IsRetired: false } || !ModuleImplementations.Contains(key))
        {
            return $"Module '{key}' is not available in this version of the application.";
        }

        if (assignments.Any(module => module.ModuleKey == key && module.IsAvailable(now)))
        {
            return $"Module '{key}' is already active for this tenant.";
        }

        // Every workspace has the essential modules, so they are never a missing dependency.
        var missing = definitions
            .Where(module => definition.DependencyKeys.Contains(module.Key, StringComparer.Ordinal) && !module.IsEssential
                && !assignments.Any(assignment => assignment.ModuleKey == module.Key && assignment.IsAvailable(now)))
            .Select(module => module.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        return missing.Length == 0 ? null : $"Enable these modules first: {string.Join(", ", missing)}.";
    }

    /// <summary>The names of the workspace's available modules that stop working without this one.</summary>
    public static IReadOnlyList<string> FindDependents(
        IReadOnlyCollection<ModuleDefinition> definitions,
        IReadOnlyCollection<TenantModule> assignments,
        string moduleKey,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(assignments);

        var key = ModuleKeys.Normalize(moduleKey);

        return [.. definitions
            .Where(module => module.DependencyKeys.Contains(key, StringComparer.Ordinal)
                && assignments.Any(assignment => assignment.ModuleKey == module.Key && assignment.IsAvailable(now)))
            .Select(module => module.Name)
            .Order(StringComparer.Ordinal)];
    }
}
