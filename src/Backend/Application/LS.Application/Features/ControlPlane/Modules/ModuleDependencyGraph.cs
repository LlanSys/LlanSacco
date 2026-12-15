namespace LS.Application.Features.ControlPlane.Modules;

/// <summary>Works out which modules can be used, given the modules each one depends on.</summary>
public static class ModuleDependencyGraph
{
    private const int MaxDepth = 64;

    /// <summary>The candidates whose dependencies, direct and indirect, are all candidates too. A cycle makes its modules unusable.</summary>
    public static IReadOnlySet<string> Resolve(IReadOnlyDictionary<string, string[]> dependencies, IReadOnlySet<string> candidates)
    {
        var resolved = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        bool Visit(string key, HashSet<string> path)
        {
            if (resolved.TryGetValue(key, out var ready))
            {
                return ready;
            }

            if (!candidates.Contains(key) || !dependencies.TryGetValue(key, out var parents) || path.Count >= MaxDepth || !path.Add(key))
            {
                return false;
            }

            ready = parents.All(parent => Visit(parent, path));
            path.Remove(key);
            resolved[key] = ready;
            return ready;
        }

        return candidates
            .Where(key => Visit(key, new HashSet<string>(StringComparer.OrdinalIgnoreCase)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsAcyclic(IReadOnlyDictionary<string, string[]> dependencies)
        => Resolve(dependencies, dependencies.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase)).Count == dependencies.Count;
}
