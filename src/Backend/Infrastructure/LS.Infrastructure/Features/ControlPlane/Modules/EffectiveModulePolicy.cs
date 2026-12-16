using LS.Application.Features.ControlPlane.Modules;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.IAM.Permissions.Contracts;
using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Infrastructure.Features.ControlPlane.Modules;

/// <summary>Works out, once per request, which modules, permissions and pages the current workspace can use. Ported from StarterTemplate.</summary>
internal sealed class EffectiveModulePolicy(
    IControlPlaneUnitOfWork unit,
    ICurrentTenantProvider tenantProvider,
    IWorkspacePermissionDirectory permissions,
    TimeProvider timeProvider) : IEffectiveModulePolicy
{
    private const string EnabledFlag = "enabled";

    private Guid? _scopeTenant;
    private Task<EffectiveModuleAccess>? _pending;

    public Task<EffectiveModuleAccess> GetAsync(CancellationToken cancellationToken = default)
    {
        var id = tenantProvider.TenantId;

        if (_pending is null || _scopeTenant != id)
        {
            _scopeTenant = id;
            _pending = LoadAsync(id, null, cancellationToken);
        }

        return _pending;
    }

    public Task<EffectiveModuleAccess> PreviewAsync(string moduleKey, CancellationToken cancellationToken = default)
    {
        return LoadAsync(tenantProvider.TenantId, moduleKey, cancellationToken);
    }

    private async Task<EffectiveModuleAccess> LoadAsync(Guid tenantId, string? additionalModule, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var definitions = await unit.ModuleDefinitionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);
        var catalogue = await unit.ModuleCatalogueRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);
        var tenant = await unit.TenantRepository.FirstOrDefaultAsync(
            query => query.Where(item => item.Id == tenantId).Select(item => new
            {
                item.Status,
                Assignments = item.Modules
                    .Where(module => module.IsActive && (module.ExpiresAt == null || module.ExpiresAt > now))
                    .Select(module => module.ModuleKey)
                    .ToArray()
            }),
            cancellationToken).ConfigureAwait(false);

        // A workspace's own row overrides the platform default of the same flag.
        var flags = await unit.ModuleFeatureFlagRepository.ListAsync(
            query => query.Where(flag => flag.ScopeTenantId == Guid.Empty || flag.ScopeTenantId == tenantId),
            cancellationToken).ConfigureAwait(false);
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

        if (tenant?.Status != TenantStatus.Active)
        {
            candidates.Clear();
        }
        else
        {
            candidates.IntersectWith(additionalModule is null
                ? tenant.Assignments
                : [.. tenant.Assignments, ModuleKeys.Normalize(additionalModule)]);
        }

        // Permissions the workspace added itself belong to no module here; like the template, they come with Identity.
        var privatePermissions = await permissions.ListAsync(cancellationToken).ConfigureAwait(false);

        return new EffectiveModuleAccess
        {
            Modules = ModuleDependencyGraph.Resolve(
                definitions.ToDictionary(module => module.Key, module => module.DependencyKeys, StringComparer.OrdinalIgnoreCase), candidates),
            Catalogue = catalogue,
            EnabledFlags = enabledFlags,
            PrivatePermissionModules = privatePermissions.ToDictionary(
                permission => permission.Key, permission => permission.ModuleKey ?? "iam", StringComparer.OrdinalIgnoreCase),
            InactivePrivatePermissions = privatePermissions.Where(permission => !permission.IsActive)
                .Select(permission => permission.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
        };
    }
}
