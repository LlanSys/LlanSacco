using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Menus.Mappings;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Modules;
using LS.SharedKernel.Features.IAM.Menus;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Menus.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Menus.Queries;



internal sealed class GetNavigationMenusQueryHandler(
    IEffectiveNavigation navigation,
    IEffectiveModulePolicy policy,
    ILogger<GetNavigationMenusQueryHandler> logger)
    : IRequestHandler<GetNavigationMenusQuery, AppResponse<IReadOnlyList<MenuResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<MenuResponse>>> Handle(GetNavigationMenusQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
            // Platform permissions belong to no workspace module; PlatformPermissions and the API decide those.
            var permissionSet = query.PermissionKeys
                .Where(key => PlatformPermissions.IsDefined(key) || access.PermissionAvailable(key))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var rows = await navigation.GetAsync(cancellationToken).ConfigureAwait(false);
            var byId = rows.ToDictionary(row => row.Menu.Id);

            bool Permitted(MenuItem menu) =>
                byId[menu.Id] is { Available: true } row
                && menu.IsActive
                && (menu.RequiredPermissionKey is null || permissionSet.Contains(menu.RequiredPermissionKey))
                && (row.Definition is null || row.Definition.PermissionKeys.All(permissionSet.Contains))
                && PageAccess.CanOpen(menu.Url, permissionSet)
                && (!string.Equals(menu.Url, "/control-panel", StringComparison.OrdinalIgnoreCase) || PlatformPermissions.OpensControlPanel(permissionSet));

            // Ancestors outside the requested placement still decide whether their children are visible.
            var placed = NavigationHierarchy.Visible(rows.Select(static row => row.Menu), Permitted)
                .Where(menu => string.Equals(menu.Placement, query.Placement, StringComparison.OrdinalIgnoreCase))
                .ToList();

            return AppResponses.Success<IReadOnlyList<MenuResponse>>(placed.ToTree());
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(GetNavigationMenusQueryHandler), ex);
            throw;
        }
    }
}
