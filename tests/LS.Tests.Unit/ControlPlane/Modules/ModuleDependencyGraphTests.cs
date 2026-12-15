using LS.Application.Features.ControlPlane.Modules;

namespace LS.Tests.Unit.ControlPlane.Modules;

public sealed class ModuleDependencyGraphTests
{
    private static readonly Dictionary<string, string[]> Dependencies = new(StringComparer.OrdinalIgnoreCase)
    {
        ["core"] = [],
        ["accounting"] = ["core"],
        ["membership"] = ["core"],
        ["banking"] = ["core", "accounting", "membership"],
        ["loans"] = ["core", "banking"]
    };

    [Fact]
    public void A_module_is_usable_only_when_all_its_dependencies_are()
    {
        var usable = ModuleDependencyGraph.Resolve(Dependencies, Set("Core", "Membership", "Banking", "Loans"));

        Assert.Equal(["Core", "Membership"], usable.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_module_without_a_definition_is_not_usable()
    {
        Assert.DoesNotContain("unknown", ModuleDependencyGraph.Resolve(Dependencies, Set("core", "unknown")));
    }

    [Fact]
    public void Modules_in_a_cycle_are_not_usable()
    {
        var cyclic = new Dictionary<string, string[]>(Dependencies, StringComparer.OrdinalIgnoreCase) { ["accounting"] = ["core", "loans"] };

        Assert.True(ModuleDependencyGraph.IsAcyclic(Dependencies));
        Assert.False(ModuleDependencyGraph.IsAcyclic(cyclic));
        Assert.Equal(["core", "membership"], ModuleDependencyGraph.Resolve(cyclic, cyclic.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Pages_are_bound_to_the_module_that_provides_them()
    {
        Assert.Equal("loans", ModulePageBindings.Owner("/Loans/Products"));
        Assert.True(ModulePageBindings.IsImplemented("/checkoff/batches", "CheckOff"));
        Assert.False(ModulePageBindings.IsImplemented("/checkoff/batches", "hr"));
        Assert.Null(ModulePageBindings.Owner("/control-panel"));
        Assert.True(ModuleImplementations.Contains("Banking"));
        Assert.False(ModuleImplementations.Contains("unknown"));
    }

    private static HashSet<string> Set(params string[] keys) => new(keys, StringComparer.OrdinalIgnoreCase);
}
