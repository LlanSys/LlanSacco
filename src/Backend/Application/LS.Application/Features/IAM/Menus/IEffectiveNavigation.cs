using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Menus.Dtos;

namespace LS.Application.Features.IAM.Menus;

/// <summary>
/// The current workspace's navigation: the pages of the module catalogue, with the workspace's changes, and the entries it
/// added itself.
/// </summary>
public interface IEffectiveNavigation
{
    Task<IReadOnlyList<ResolvedNavigationItem>> GetAsync(CancellationToken cancellationToken);

    Task<AppResponse<MenuResponse>> SaveOverrideAsync(
        ResolvedNavigationItem item, UpdateMenuRequest request, string userId, CancellationToken cancellationToken);

    /// <summary>Drops the workspace's changes to a built-in entry.</summary>
    Task<AppResponse<MenuResponse>> ResetAsync(Guid id, string userId, CancellationToken cancellationToken);
}
