using LS.Application.Features.ControlPlane.Modules;
using LS.Domain.Features.ControlPlane.Modules.Entities;

namespace LS.Tests.Integration.TestFixtures;

/// <summary>A workspace that can use the given modules, in a deployment whose catalogue has the given permissions.</summary>
internal sealed class FixedModulePolicy(IEnumerable<string> modules, params (string Key, string Module)[] permissions) : IEffectiveModulePolicy
{
    public HashSet<string> Modules { get; } = modules.ToHashSet(StringComparer.OrdinalIgnoreCase);

    public List<ModuleCatalogueEntry> Catalogue { get; } =
    [
        .. permissions.Select(static permission => new ModuleCatalogueEntry
        {
            ModuleKey = permission.Module,
            Key = permission.Key,
            Title = permission.Key,
            Kind = ModuleCatalogueKind.Permission,
            CreatedBy = "fixture"
        })
    ];

    public int Calls { get; private set; }

    public Task<EffectiveModuleAccess> GetAsync(CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult(new EffectiveModuleAccess
        {
            Modules = Modules,
            Catalogue = Catalogue,
            EnabledFlags = new HashSet<string>(StringComparer.Ordinal)
        });
    }

    public Task<EffectiveModuleAccess> PreviewAsync(string moduleKey, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}
