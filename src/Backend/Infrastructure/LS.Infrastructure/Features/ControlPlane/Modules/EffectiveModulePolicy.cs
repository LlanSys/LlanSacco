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

        // A workspace that is not active can use nothing.
        string[] assigned = tenant?.Status != TenantStatus.Active ? []
            : additionalModule is null ? tenant.Assignments
            : [.. tenant.Assignments, ModuleKeys.Normalize(additionalModule)];
        var available = ModuleAvailability.Resolve(definitions, flags, assigned);

        // Permissions the workspace added itself belong to no module here; like the template, they come with Identity.
        var privatePermissions = await permissions.ListAsync(cancellationToken).ConfigureAwait(false);

        return new EffectiveModuleAccess
        {
            Modules = available.Modules,
            Catalogue = catalogue,
            EnabledFlags = available.EnabledFlags,
            PrivatePermissionModules = privatePermissions.ToDictionary(
                permission => permission.Key, permission => permission.ModuleKey ?? "iam", StringComparer.OrdinalIgnoreCase),
            InactivePrivatePermissions = privatePermissions.Where(permission => !permission.IsActive)
                .Select(permission => permission.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
        };
    }
}
