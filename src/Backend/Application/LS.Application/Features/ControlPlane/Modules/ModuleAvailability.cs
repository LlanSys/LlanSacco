using LS.Domain.Features.ControlPlane.Modules.Entities;

namespace LS.Application.Features.ControlPlane.Modules;

/// <summary>Works out which modules a workspace can use from what it is assigned and what the platform has switched on.</summary>
public sealed record ModuleAvailability(IReadOnlySet<string> Modules, IReadOnlySet<string> EnabledFlags, IReadOnlySet<string> SwitchedOff)
{
    /// <summary>The flag that switches a whole module off, for the platform or for one workspace.</summary>
    public const string EnabledFlag = "enabled";

    /// <param name="flags">The platform defaults and the workspace's own flags, which override them.</param>
    /// <param name="assigned">The modules the workspace has now.</param>
    public static ModuleAvailability Resolve(
        IReadOnlyCollection<ModuleDefinition> definitions, IReadOnlyCollection<ModuleFeatureFlag> flags, IEnumerable<string> assigned)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(flags);

        var defaults = flags.Where(flag => flag.ScopeTenantId == Guid.Empty).ToArray();
        var overrides = flags.Where(flag => flag.ScopeTenantId != Guid.Empty)
            .ToDictionary(flag => $"{flag.ModuleKey}:{flag.Key}", flag => flag.IsEnabled, StringComparer.Ordinal);
        var enabledFlags = defaults
            .Where(flag => overrides.GetValueOrDefault($"{flag.ModuleKey}:{flag.Key}", flag.IsEnabled))
            .Select(flag => $"{flag.ModuleKey}:{flag.Key}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var switchedOff = defaults
            .Where(flag => flag.Key == EnabledFlag && !enabledFlags.Contains($"{flag.ModuleKey}:{EnabledFlag}"))
            .Select(flag => flag.ModuleKey)
            .ToHashSet(StringComparer.Ordinal);

        var candidates = definitions
            .Where(module => module.IsActive && !module.IsRetired && ModuleImplementations.Contains(module.Key) && !switchedOff.Contains(module.Key))
            .Select(module => module.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        candidates.IntersectWith(assigned);

        return new ModuleAvailability(
            ModuleDependencyGraph.Resolve(
                definitions.ToDictionary(module => module.Key, module => module.DependencyKeys, StringComparer.OrdinalIgnoreCase), candidates),
            enabledFlags,
            switchedOff);
    }
}
