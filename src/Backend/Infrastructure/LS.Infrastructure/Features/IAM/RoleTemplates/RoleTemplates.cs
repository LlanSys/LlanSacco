using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Permissions.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using LS.SharedKernel.Features.IAM.Users;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.IAM.RoleTemplates;

internal sealed class RoleTemplates(
    IEffectiveModulePolicy policy,
    RoleManager<AppRole> roles,
    IamDBContext iam,
    IIamUnitOfWork unit,
    ICurrentTenantProvider tenant,
    IamDelegation delegation) : IRoleTemplates
{
    public async Task<IReadOnlyList<RoleTemplateResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
        var titles = access.Catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Permission)
            .ToDictionary(entry => entry.Key, entry => entry.Title, StringComparer.OrdinalIgnoreCase);
        var linked = await iam.Roles.AsNoTracking()
            .Where(role => role.TemplateKey != null)
            .Select(role => new
            {
                role.Name,
                role.TemplateKey,
                role.TemplateVersion,
                Held = iam.RoleClaims
                    .Where(claim => claim.RoleId == role.Id && claim.ClaimType == PlatformAccess.PermissionClaim && claim.ClaimValue != null)
                    .Select(claim => claim.ClaimValue!)
                    .ToList()
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        // The setup-owned administrator role is kept up to date by itself, so its template is never applied by hand.
        var templates = access.Catalogue
            .Where(entry => entry.Kind == ModuleCatalogueKind.RoleTemplate
                && entry.Key != RoleAccessRules.TenantAdministratorTemplateKey && access.EntryAvailable(entry))
            .OrderBy(entry => entry.Title, StringComparer.Ordinal)
            .Select(template =>
            {
                var (available, pending) = RoleTemplateGrant.Split(template, access);
                var uses = linked.Where(role => role.TemplateKey == template.Key)
                    .OrderBy(role => role.Name, StringComparer.Ordinal)
                    .Select(role => new RoleTemplateUseResponse(role.Name!, role.TemplateVersion,
                        Titles(available.Except(role.Held, StringComparer.OrdinalIgnoreCase))));

                return new RoleTemplateResponse(template.Key, template.Title, template.Description, template.Version,
                    Titles(available), Titles(pending), [.. uses]);
            });

        return [.. templates];

        string[] Titles(IEnumerable<string> keys) => [.. keys.Select(key => titles.GetValueOrDefault(key, key)).Order(StringComparer.Ordinal)];
    }

    public async Task<AppResponse<AdminRoleListResponse>> ApplyAsync(ApplyRoleTemplateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = request.RoleName.Trim();

        if (IamDelegation.IsProtectedRole(name))
        {
            return AppResponses.Failure<AdminRoleListResponse>(AppError.Forbidden(DelegationMessages.AdministratorRolePermissions));
        }

        if (IamDelegation.IsMemberRole(name))
        {
            return AppResponses.Failure<AdminRoleListResponse>(AppError.Forbidden(DelegationMessages.MemberRolePermissions));
        }

        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);

        if (access.RoleTemplate(request.TemplateKey.Trim()) is not { } template || !access.EntryAvailable(template))
        {
            return AppResponses.Failure<AdminRoleListResponse>("This role template is not available in your workspace.");
        }

        if (template.Version != request.ExpectedVersion)
        {
            return AppResponses.Conflict<AdminRoleListResponse>("The template has changed. Reopen it to see its permissions before applying it.");
        }

        var (available, pending) = RoleTemplateGrant.Split(template, access);

        if (!delegation.CanDelegate(available))
        {
            return AppResponses.Failure<AdminRoleListResponse>(AppError.Forbidden(DelegationMessages.Permissions));
        }

        // A deleted role keeps its name. Applying its own template brings it back, empty; other deleted roles stay deleted.
        var normalizedName = roles.NormalizeKey(name);
        var existing = await iam.Roles.IgnoreQueryFilters().AsTracking()
            .SingleOrDefaultAsync(role => role.TenantId == tenant.TenantId && role.NormalizedName == normalizedName, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null && existing.TemplateKey != template.Key)
        {
            return AppResponses.Conflict<AdminRoleListResponse>(existing.IsDeleted
                ? "A deleted role had this name. Choose a different name."
                : "Another role has this name. Choose a different name.");
        }

        return await unit.ExecuteInTransactionAsync(async () =>
        {
            var role = existing ?? new AppRole { TenantId = tenant.TenantId, Name = name, ModuleKey = template.ModuleKey, TemplateKey = template.Key };
            var held = (await iam.RoleClaims.AsNoTracking()
                .Where(claim => claim.RoleId == role.Id && claim.ClaimType == PlatformAccess.PermissionClaim && claim.ClaimValue != null)
                .Select(claim => claim.ClaimValue!)
                .ToListAsync(cancellationToken).ConfigureAwait(false)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            role.IsDeleted = false;
            role.DeletedAt = null;
            role.DeletedBy = null;
            role.TemplateVersion = template.Version;
            role.PendingOptionalPermissionKeys = [.. pending.Where(key => !held.Contains(key))];

            // Role claims have no unique index. Saving the role first makes a concurrent change fail.
            var saved = existing is null
                ? await roles.CreateAsync(role).ConfigureAwait(false)
                : await roles.UpdateAsync(role).ConfigureAwait(false);

            if (!saved.Succeeded)
            {
                throw new InvalidOperationException("The role template could not be applied.");
            }

            iam.RoleClaims.AddRange(available.Where(key => !held.Contains(key)).Select(key => new IdentityRoleClaim<string>
            {
                RoleId = role.Id,
                ClaimType = PlatformAccess.PermissionClaim,
                ClaimValue = key
            }));
            await unit.CompleteAsync(cancellationToken).ConfigureAwait(false);

            return AppResponses.Success("Role template applied.", new AdminRoleListResponse(role.Id, role.Name!, role.NormalizedName!,
                role.DepartmentId, role.DepartmentId.HasValue ? "Department-scoped" : "Global", 0));
        }, cancellationToken).ConfigureAwait(false);
    }
}
