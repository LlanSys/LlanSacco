using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Permissions.Mappings;
using LS.Application.Features.IAM.ReferenceData.Mappings;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;

namespace LS.Application.Features.IAM.ReferenceData;

/// <inheritdoc cref="IWorkspaceReferenceData"/>
public sealed class WorkspaceReferenceData(IIamUnitOfWork unitOfWork, IEffectiveModulePolicy policy) : IWorkspaceReferenceData
{
    private static readonly (string Key, string Label)[] BuiltInIcons =
    [
        ("AccountTree", "Account tree"), ("AdminPanelSettings", "Admin panel"), ("AutoStories", "Story/book"), ("Badge", "Badge"),
        ("Business", "Business"), ("CreditCard", "Credit card"), ("Dashboard", "Dashboard"), ("Devices", "Devices"), ("Group", "Group"),
        ("LockPerson", "Security lock"), ("Menu", "Generic menu"), ("MenuOpen", "Menu"), ("Settings", "Settings")
    ];

    public async Task<IReadOnlyList<ReferenceCatalogItemResponse>> ListAsync(string catalogType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalogType);

        var type = catalogType.Trim().ToLowerInvariant();
        var own = await OwnAsync(type, cancellationToken).ConfigureAwait(false);
        var builtIn = BuiltIn(type, await policy.GetAsync(cancellationToken).ConfigureAwait(false));

        return
        [
            .. own.Concat(builtIn)
                .DistinctBy(item => Identity(type, item), StringComparer.OrdinalIgnoreCase)
                .OrderBy(static item => item.ParentKey, StringComparer.OrdinalIgnoreCase)
                .ThenBy(static item => item.Label, StringComparer.OrdinalIgnoreCase)
        ];
    }

    public async Task<bool> ContainsAsync(string catalogType, string key, string? parentKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);

        return (await ListAsync(catalogType, cancellationToken).ConfigureAwait(false)).Any(item => item.IsActive
            && string.Equals(item.Key, key.Trim(), StringComparison.OrdinalIgnoreCase)
            && (parentKey is null || string.Equals(item.ParentKey, parentKey.Trim(), StringComparison.OrdinalIgnoreCase)));
    }

    // A page may be offered in more than one place, and a resource in more than one context.
    private static string Identity(string type, ReferenceCatalogItemResponse item) => type switch
    {
        ReferenceCatalogTypes.MenuRoutes => $"{item.ParentKey}|{item.Url}",
        ReferenceCatalogTypes.PermissionResources => $"{item.ParentKey}|{item.Key}",
        _ => item.Key
    };

    private async Task<IEnumerable<ReferenceCatalogItemResponse>> OwnAsync(string type, CancellationToken cancellationToken) => type switch
    {
        ReferenceCatalogTypes.PermissionContexts =>
            (await unitOfWork.PermissionContextRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false)).Select(static item => item.ToResponse()),
        ReferenceCatalogTypes.PermissionResources =>
            (await unitOfWork.PermissionResourceRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false)).Select(static item => item.ToResponse()),
        ReferenceCatalogTypes.PermissionActions =>
            (await unitOfWork.PermissionActionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false)).Select(static item => item.ToResponse()),
        ReferenceCatalogTypes.MenuPlacements =>
            (await unitOfWork.MenuPlacementRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false)).Select(static item => item.ToResponse()),
        ReferenceCatalogTypes.MenuIcons =>
            (await unitOfWork.MenuIconRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false)).Select(static item => item.ToResponse()),
        ReferenceCatalogTypes.MenuRoutes =>
            (await unitOfWork.MenuRouteRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false)).Select(static item => item.ToResponse()),
        _ => []
    };

    private static IEnumerable<ReferenceCatalogItemResponse> BuiltIn(string type, EffectiveModuleAccess access) => type switch
    {
        ReferenceCatalogTypes.PermissionContexts =>
            Permissions(access).Select(permission => Item(type, permission.Context, ContextLabel(permission.Context))),
        ReferenceCatalogTypes.PermissionResources =>
            Permissions(access).Select(permission => Item(type, permission.Resource, Label(permission.Resource), permission.Context)),
        ReferenceCatalogTypes.PermissionActions =>
            Permissions(access).Select(permission => Item(type, permission.Action, Label(permission.Action))),
        ReferenceCatalogTypes.MenuPlacements =>
            [Item(type, "Sidebar", "Sidebar", description: "Main application navigation."), Item(type, "AdminCenter", "Admin Center", description: "Administration landing tiles.")],
        ReferenceCatalogTypes.MenuIcons =>
            BuiltInIcons.Select(icon => Item(type, icon.Key, icon.Label)).Concat(access.AvailablePages.Select(page => Item(type, page.Icon, page.Icon))),
        ReferenceCatalogTypes.MenuRoutes =>
            access.AvailablePages.Where(static page => page.Path.Length > 0).Select(page => Item(type, page.Key, page.Title, page.Placement, page.Path, page.Description)),
        _ => []
    };

    private static IEnumerable<PermissionResponse> Permissions(EffectiveModuleAccess access) => access.Catalogue
        .Where(entry => entry.Kind == ModuleCatalogueKind.Permission && access.EntryAvailable(entry))
        .Select(static entry => entry.ToPermissionResponse());

    private static ReferenceCatalogItemResponse Item(
        string type, string key, string label, string? parentKey = null, string? url = null, string description = "")
        => new(Guid.Empty, type, key, label, description, parentKey, url, true) { IsBuiltIn = true };

    private static string ContextLabel(string context) => context switch
    {
        "HR" => "Human Resources",
        "IAM" => "Identity and Access",
        _ => context
    };

    /// <summary>"banking-products" becomes "Banking products".</summary>
    private static string Label(string key)
    {
        var words = key.Replace('-', ' ').Replace('_', ' ').Replace('.', ' ');
        return string.Concat(char.ToUpperInvariant(words[0]).ToString(), words.AsSpan(1));
    }
}
