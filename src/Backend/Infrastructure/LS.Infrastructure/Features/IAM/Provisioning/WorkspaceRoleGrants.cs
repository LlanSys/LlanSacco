using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Permissions.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using LS.SharedKernel.Features.IAM.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.IAM.Provisioning;

/// <summary>
/// Creates the roles a workspace lacks and adds the permissions its modules bring. Only adds. Callers first check that this
/// host serves the workspace.
/// </summary>
internal sealed partial class WorkspaceRoleGrants(
    TenantRoleProvisioner roleProvisioner,
    IServiceScopeFactory scopes,
    ILogger<WorkspaceRoleGrants> logger)
{
    public async Task GrantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await roleProvisioner.EnsureDefaultRolesAsync(tenantId, ICurrentActorProvider.SystemActor, cancellationToken).ConfigureAwait(false);

        // A fresh scope targets the workspace's database and reads module access as committed.
        await using var scope = WorkspaceScope(tenantId);
        var access = await scope.ServiceProvider.GetRequiredService<IEffectiveModulePolicy>()
            .GetAsync(cancellationToken).ConfigureAwait(false);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var unit = scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();
        var snapshot = await LoadRolesAsync(iam, tenantId, QueryTrackingBehavior.TrackAll, cancellationToken).ConfigureAwait(false);

        foreach (var grant in Plan(snapshot, tenantId, access))
        {
            await unit.ExecuteInTransactionAsync(async () =>
            {
                // Role claims have no unique index. Saving the role first makes a concurrent grant fail: an existing role on
                // its concurrency stamp, a new one on its unique name.
                grant.Role.PendingOptionalPermissionKeys = grant.StillPending;
                Ensure(grant.IsNew
                    ? await roles.CreateAsync(grant.Role).ConfigureAwait(false)
                    : await roles.UpdateAsync(grant.Role).ConfigureAwait(false));

                iam.RoleClaims.AddRange(grant.Missing.Select(key => new IdentityRoleClaim<string>
                {
                    RoleId = grant.Role.Id,
                    ClaimType = PlatformAccess.PermissionClaim,
                    ClaimValue = key
                }));
                await unit.CompleteAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }, cancellationToken).ConfigureAwait(false);

            LogGranted(logger, tenantId, grant.Role.Id, grant.Missing.Length);
        }
    }

    /// <summary>What each role could do that it cannot do now, if the module were enabled. Changes nothing.</summary>
    public async Task<IReadOnlyList<ModuleRoleGainResponse>> PreviewAsync(Guid tenantId, string moduleKey, CancellationToken cancellationToken)
    {
        await using var scope = WorkspaceScope(tenantId);
        var policy = scope.ServiceProvider.GetRequiredService<IEffectiveModulePolicy>();
        var current = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
        var next = await policy.PreviewAsync(moduleKey, cancellationToken).ConfigureAwait(false);
        var snapshot = await LoadRolesAsync(
            scope.ServiceProvider.GetRequiredService<IamDBContext>(), tenantId, QueryTrackingBehavior.NoTracking, cancellationToken).ConfigureAwait(false);
        var plan = Plan(snapshot, tenantId, next);
        var granted = plan.Where(grant => !grant.IsNew).ToDictionary(grant => grant.Role.Id, grant => grant.Missing, StringComparer.Ordinal);
        var titles = next.Catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Permission)
            .ToDictionary(entry => entry.Key, entry => entry.Title, StringComparer.OrdinalIgnoreCase);

        // A role may already hold permissions of a module that is off. They start working too, so the operator sees them.
        var gains = snapshot.Roles.Where(role => !role.IsDeleted)
            .Select(role => (role.Name, IsNew: false, Keys: snapshot.Held(role).Where(key => !Usable(current, key))
                .Union(granted.GetValueOrDefault(role.Id, []), StringComparer.OrdinalIgnoreCase)))
            .Concat(plan.Where(grant => grant.IsNew).Select(grant => (grant.Role.Name, IsNew: true, Keys: grant.Missing.AsEnumerable())))
            .Select(gain => new ModuleRoleGainResponse(gain.Name!, gain.IsNew,
                [.. gain.Keys.Where(key => Usable(next, key)).Select(key => titles.GetValueOrDefault(key, key)).Order(StringComparer.Ordinal)]))
            .Where(gain => gain.IsNew || gain.Permissions.Count > 0)
            .OrderBy(gain => gain.IsNew)
            .ThenBy(gain => gain.RoleName, StringComparer.Ordinal);

        return [.. gains];
    }

    /// <summary>The workspace's roles whose template was never applied, or has changed since, and would add permissions.</summary>
    public async Task<IReadOnlyList<string>> ListRolesToReviewAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await using var scope = WorkspaceScope(tenantId);
        var templates = await scope.ServiceProvider.GetRequiredService<IRoleTemplates>().ListAsync(cancellationToken).ConfigureAwait(false);

        return [.. templates.SelectMany(template => template.RolesToReview()).Select(role => role.RoleName).Order(StringComparer.Ordinal)];
    }

    /// <summary>The grant and its preview share this plan, so the operator confirms what will happen.</summary>
    private static List<RoleGrant> Plan(RoleSnapshot snapshot, Guid tenantId, EffectiveModuleAccess access)
    {
        var plan = new List<RoleGrant>();
        var active = snapshot.Roles.Where(role => !role.IsDeleted).ToArray();
        var administrator = active.FirstOrDefault(role => role.Name == RoleAccessRules.TenantAdministratorRole
            && role.TemplateKey == RoleAccessRules.TenantAdministratorTemplateKey);

        if (administrator is not null)
        {
            var held = snapshot.Held(administrator);
            string[] missing = [.. access.AvailablePermissionKeys
                .Concat(access.PrivatePermissionModules.Keys.Where(access.PermissionAvailable))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(key => !held.Contains(key))];

            if (missing.Length > 0)
            {
                plan.Add(new RoleGrant(administrator, false, missing, administrator.PendingOptionalPermissionKeys));
            }
        }

        foreach (var role in active.Where(role => role.PendingOptionalPermissionKeys.Length > 0 && !RoleAccessRules.IsProtectedRole(role.Name)))
        {
            // The template must still offer the permission: it may have been withdrawn since it was applied.
            string[] ready = access.RoleTemplate(role.TemplateKey) is { } template && access.EntryAvailable(template)
                ? [.. role.PendingOptionalPermissionKeys
                    .Where(key => template.OptionalPermissionKeys.Contains(key, StringComparer.OrdinalIgnoreCase) && Usable(access, key))]
                : [];

            if (ready.Length > 0)
            {
                var held = snapshot.Held(role);
                plan.Add(new RoleGrant(role, false, [.. ready.Where(key => !held.Contains(key))],
                    [.. role.PendingOptionalPermissionKeys.Except(ready, StringComparer.OrdinalIgnoreCase)]));
            }
        }

        // A job role is created once. One that exists is the workspace's to change: its administrator applies the template
        // again when they want its permissions. One that was renamed keeps its template key, and a deleted one stays deleted.
        var templates = snapshot.Roles.Select(role => role.TemplateKey).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var names = snapshot.Roles.Select(role => role.Name).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var template in access.Catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.RoleTemplate
            && entry.Key != RoleAccessRules.TenantAdministratorTemplateKey && access.EntryAvailable(entry)
            && !templates.Contains(entry.Key) && !names.Contains(entry.Title)))
        {
            var (available, pending) = RoleTemplateGrant.Split(template, access);
            plan.Add(new RoleGrant(
                new AppRole
                {
                    Name = template.Title,
                    TenantId = tenantId,
                    ModuleKey = template.ModuleKey,
                    TemplateKey = template.Key,
                    TemplateVersion = template.Version
                },
                true, available, pending));
        }

        return plan;
    }

    private static bool Usable(EffectiveModuleAccess access, string key) => access.PermissionRegistered(key) && access.PermissionAvailable(key);

    private static async Task<RoleSnapshot> LoadRolesAsync(
        IamDBContext iam, Guid tenantId, QueryTrackingBehavior tracking, CancellationToken cancellationToken)
    {
        // Deleted roles count too: they keep their name, and their template is not applied again.
        var roles = await iam.Roles.IgnoreQueryFilters().AsTracking(tracking)
            .Where(role => role.TenantId == tenantId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var claims = await (
            from claim in iam.RoleClaims.AsNoTracking()
            join role in iam.Roles.IgnoreQueryFilters() on claim.RoleId equals role.Id
            where role.TenantId == tenantId && claim.ClaimType == PlatformAccess.PermissionClaim && claim.ClaimValue != null
            select new { claim.RoleId, Key = claim.ClaimValue! })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return new RoleSnapshot(roles, claims.GroupBy(claim => claim.RoleId, StringComparer.Ordinal).ToDictionary(
            group => group.Key,
            group => group.Select(claim => claim.Key).ToHashSet(StringComparer.OrdinalIgnoreCase),
            StringComparer.Ordinal));
    }

    private AsyncServiceScope WorkspaceScope(Guid tenantId)
    {
        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(tenantId, ICurrentActorProvider.SystemActor);
        return scope;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("A workspace role could not be saved.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Workspace {TenantId} role {RoleId} gained {Count} module permissions.")]
    private static partial void LogGranted(ILogger logger, Guid tenantId, string roleId, int count);

    /// <summary>One role's change. <paramref name="Missing"/> can be empty when only the pending list changes.</summary>
    private sealed record RoleGrant(AppRole Role, bool IsNew, string[] Missing, string[] StillPending);

    private sealed record RoleSnapshot(IReadOnlyList<AppRole> Roles, Dictionary<string, HashSet<string>> Permissions)
    {
        public HashSet<string> Held(AppRole role) => Permissions.GetValueOrDefault(role.Id) ?? [];
    }
}
