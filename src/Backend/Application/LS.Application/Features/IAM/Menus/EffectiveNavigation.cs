using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.ReferenceData;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Menus.Dtos;

namespace LS.Application.Features.IAM.Menus;

/// <inheritdoc cref="IEffectiveNavigation"/>
/// <remarks>
/// Ported from StarterTemplate. The first workspace also has a stored row for each built-in entry, from before the module
/// catalogue. Those rows count as its changes until it saves or resets the entry. Rows and catalogue entries share ids.
/// </remarks>
public sealed class EffectiveNavigation(
    IIamUnitOfWork unitOfWork,
    IEffectiveModulePolicy policy,
    IWorkspaceReferenceData referenceData) : IEffectiveNavigation
{
    public async Task<IReadOnlyList<ResolvedNavigationItem>> GetAsync(CancellationToken cancellationToken)
    {
        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
        var pages = access.Catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Page).ToArray();
        var pageIds = pages.ToDictionary(page => page.Key, page => page.Id, StringComparer.Ordinal);
        var stored = (await unitOfWork.MenuRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false)).ToDictionary(menu => menu.Id);
        var overrides = (await unitOfWork.NavigationOverrideRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false))
            .ToDictionary(change => change.PageKey, StringComparer.Ordinal);

        var rows = new List<ResolvedNavigationItem>(pages.Length + stored.Count);
        foreach (var page in pages)
        {
            overrides.TryGetValue(page.Key, out var change);
            stored.Remove(page.Id, out var row);
            rows.Add(Resolve(page, row, change, access, pageIds));
        }

        rows.AddRange(stored.Values.Select(menu => new ResolvedNavigationItem(menu, null, IsAvailable(menu, access), false, 0)));

        return rows;
    }

    public async Task<AppResponse<MenuResponse>> SaveOverrideAsync(
        ResolvedNavigationItem item, UpdateMenuRequest request, string userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(request);

        if (item.Definition is not { } page || !item.Available)
        {
            return AppResponses.NotFound<MenuResponse>("Menu not found.");
        }

        if (!string.Equals(request.Url.Trim(), page.Path, StringComparison.OrdinalIgnoreCase))
        {
            return AppResponses.Failure<MenuResponse>("A built-in menu always opens its own page. Add another menu to link to a different page.");
        }

        var placement = request.Placement.Trim();
        var extraPermission = ExtraPermission(page, request.RequiredPermissionKey);
        var error = await MenuEntryValidation.ValidateAsync(
                referenceData, policy, item.Menu, placement, request.Icon, url: null, extraPermission, page.Placement, cancellationToken).ConfigureAwait(false)
            ?? MenuEntryValidation.ValidateParent(
                await GetAsync(cancellationToken).ConfigureAwait(false), item.Menu, request.ParentId, item.Menu.DepartmentId, placement);
        if (error is not null)
        {
            return AppResponses.Failure<MenuResponse>(error);
        }

        return await ChangeAsync(page, request.ExpectedVersion, change =>
        {
            change.UsePlatformDefaults = false;
            change.Title = request.Title.Trim();
            change.Icon = request.Icon.Trim();
            change.Placement = placement;
            change.ParentId = request.ParentId;
            change.DisplayOrder = request.DisplayOrder;
            change.IsActive = request.IsActive;
            change.PermissionKeys = extraPermission is null ? [] : [extraPermission];
        }, "Menu updated.", userId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<MenuResponse>> ResetAsync(Guid id, string userId, CancellationToken cancellationToken)
    {
        var item = (await GetAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(row => row.Menu.Id == id);
        if (item is not { Definition: { } page, Available: true })
        {
            return AppResponses.NotFound<MenuResponse>("Menu not found.");
        }

        return await ChangeAsync(page, null, static change => change.UsePlatformDefaults = true, "Menu reset.", userId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<AppResponse<MenuResponse>> ChangeAsync(
        ModuleCatalogueEntry page, int? expectedVersion, Action<NavigationOverride> edit, string message, string userId, CancellationToken cancellationToken)
    {
        var existing = await unitOfWork.NavigationOverrideRepository
            .FirstOrDefaultAsync(change => change.PageKey == page.Key, cancellationToken).ConfigureAwait(false);
        if (expectedVersion is { } expected && expected != (existing?.Version ?? 0))
        {
            return AppResponses.Conflict<MenuResponse>("Someone else changed this menu. Reload the page and try again.");
        }

        if (existing is null)
        {
            var added = new NavigationOverride { PageKey = page.Key, Title = page.Title, CreatedBy = userId };
            edit(added);
            await unitOfWork.NavigationOverrideRepository.CreateAsync(added, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            edit(existing);
            existing.MarkChanged(userId);
            await unitOfWork.NavigationOverrideRepository.UpdateAsync(existing, cancellationToken).ConfigureAwait(false);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        var saved = (await GetAsync(cancellationToken).ConfigureAwait(false)).Single(row => row.Menu.Id == page.Id);

        return AppResponses.Success(message, saved.ToResponse());
    }

    private static ResolvedNavigationItem Resolve(
        ModuleCatalogueEntry page, MenuItem? row, NavigationOverride? change, EffectiveModuleAccess access, Dictionary<string, Guid> pageIds)
    {
        var version = change?.Version ?? 0;
        if (change?.UsePlatformDefaults == true)
        {
            (row, change) = (null, null);
        }

        var defaultParent = page.ParentKey is { } parent && pageIds.TryGetValue(parent, out var parentId) ? parentId : (Guid?)null;
        var extraPermission = change is not null ? change.PermissionKeys.FirstOrDefault() : ExtraPermission(page, row?.RequiredPermissionKey);
        var menu = MenuItem.Create(
            change is not null ? change.ParentId : row is not null ? row.ParentId : defaultParent,
            row?.DepartmentId,
            page.Key,
            change?.Title ?? row?.Title ?? page.Title,
            row?.Description ?? page.Description,
            page.Path,
            change?.Icon ?? row?.Icon ?? page.Icon,
            change?.Placement ?? row?.Placement ?? page.Placement,
            extraPermission ?? page.PermissionKeys.FirstOrDefault(),
            page.ModuleKey,
            change?.DisplayOrder ?? row?.DisplayOrder ?? page.DisplayOrder,
            ICurrentActorProvider.SystemActor);
        menu.Id = page.Id;
        menu.SetActive(change?.IsActive ?? row?.IsActive ?? page.ShowInNavigation);

        var available = access.EntryAvailable(page)
            && (change is not null || row?.RequiredModule is not { } module || access.Modules.Contains(module));

        return new ResolvedNavigationItem(menu, page, available, change is not null, version);
    }

    private static bool IsAvailable(MenuItem menu, EffectiveModuleAccess access)
    {
        return (menu.RequiredModule is not { } required || access.Modules.Contains(required)) && access.PageModuleEnabled(menu.Url);
    }

    /// <summary>The permission the workspace asks for on top of the page's own, which always applies.</summary>
    private static string? ExtraPermission(ModuleCatalogueEntry page, string? key)
    {
        return string.IsNullOrWhiteSpace(key) || page.PermissionKeys.Contains(key.Trim(), StringComparer.OrdinalIgnoreCase) ? null : key.Trim();
    }
}
