using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Menus.Mappings;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.Menus.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Menus.Commands;

public sealed record UpdateMenuCommand(Guid Id, UpdateMenuRequest Request, string UserId)
    : IRequest<AppResponse<MenuResponse>>, ICacheInvalidatorRequest
{
    public IReadOnlyList<string> DirectInvalidationKeys => [CacheKeys.Entity("menus", Id.ToString())];
    public IReadOnlyList<string> GroupVersionKeysToInvalidate => [CacheKeys.GroupVersion("menus")];
}

internal sealed class UpdateMenuCommandHandler(
    IIamUnitOfWork unitOfWork,
    IEffectiveModulePolicy policy,
    ILogger<UpdateMenuCommandHandler> logger)
    : IRequestHandler<UpdateMenuCommand, AppResponse<MenuResponse>>
{
    public async Task<AppResponse<MenuResponse>> Handle(UpdateMenuCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var request = command.Request;
            var menu = await unitOfWork.MenuRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
            if (menu is null)
            {
                return AppResponses.NotFound<MenuResponse>("Menu not found.");
            }

            // An entry keeps its permission while that permission's module is off; only a new one must work now.
            var newPermissionKey = string.Equals(menu.RequiredPermissionKey, request.RequiredPermissionKey?.Trim(), StringComparison.OrdinalIgnoreCase)
                ? null
                : request.RequiredPermissionKey;
            var catalogError = await ValidateCatalogAsync(unitOfWork, policy, request.Placement, request.Icon, request.Url, newPermissionKey, cancellationToken)
                .ConfigureAwait(false);
            if (catalogError is not null)
            {
                return AppResponses.Failure<MenuResponse>(catalogError);
            }

            if (request.ParentId == command.Id)
            {
                return AppResponses.Failure<MenuResponse>("A menu cannot be its own parent.");
            }

            if (request.ParentId.HasValue)
            {
                var parent = await unitOfWork.MenuRepository.FindByIdAsync(request.ParentId.Value, cancellationToken).ConfigureAwait(false);
                if (parent is null)
                {
                    return AppResponses.NotFound<MenuResponse>("Parent menu not found.");
                }

                if (!string.Equals(parent.Placement, request.Placement, StringComparison.OrdinalIgnoreCase)
                    || parent.DepartmentId != request.DepartmentId)
                {
                    return AppResponses.Failure<MenuResponse>("Parent menu must use the same placement and department scope.");
                }
            }


            menu.Update(
                request.ParentId,
                request.DepartmentId,
                menu.Key, // Prevent key change on update
                request.Title,
                request.Description,
                request.Url,
                request.Icon,
                request.Placement,
                request.RequiredPermissionKey,
                request.RequiredModule,
                request.DisplayOrder,
                request.IsActive,
                command.UserId);
            await unitOfWork.MenuRepository.UpdateAsync(menu, cancellationToken).ConfigureAwait(false);
            var saved = await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false) > 0;

            return saved ? AppResponses.Success("Menu updated.", menu.ToMenuResponse()) : AppResponses.Failure<MenuResponse>("Menu update failed.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(UpdateMenuCommandHandler), ex);
            throw;
        }
    }

    private static async Task<string?> ValidateCatalogAsync(
        IIamUnitOfWork unitOfWork,
        IEffectiveModulePolicy policy,
        string placement,
        string icon,
        string url,
        string? requiredPermissionKey,
        CancellationToken cancellationToken)
    {
        var normalizedPlacement = placement.Trim();

        var placementExists = await unitOfWork.MenuPlacementRepository
            .AnyAsync(item => item.IsActive && item.Key == normalizedPlacement, cancellationToken)
            .ConfigureAwait(false);

        if (!placementExists)
        {
            return $"Menu placement '{placement}' is not registered.";
        }

        var iconExists = await unitOfWork.MenuIconRepository
            .AnyAsync(item => item.IsActive && item.Key == icon.Trim(), cancellationToken)
            .ConfigureAwait(false);

        if (!iconExists)
        {
            return $"Menu icon '{icon}' is not registered.";
        }

        var routeExists = string.IsNullOrWhiteSpace(url)
            || await unitOfWork.MenuRouteRepository
                .AnyAsync(item => item.IsActive && item.Url == url.Trim() && item.PlacementKey == normalizedPlacement, cancellationToken)
                .ConfigureAwait(false);

        if (!routeExists)
        {
            return $"Menu route '{url}' is not registered for placement '{placement}'.";
        }

        if (string.IsNullOrWhiteSpace(requiredPermissionKey))
        {
            return null;
        }

        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);

        return PlatformPermissions.IsDefined(requiredPermissionKey.Trim())
            || (access.PermissionRegistered(requiredPermissionKey.Trim()) && access.PermissionAvailable(requiredPermissionKey.Trim()))
                ? null
                : $"Required permission '{requiredPermissionKey}' is not registered, or its module is not enabled.";
    }
}
