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

public sealed record CreateMenuCommand(CreateMenuRequest Request, string UserId)
    : IRequest<AppResponse<MenuResponse>>, ICacheInvalidatorRequest
{
    public IReadOnlyList<string> DirectInvalidationKeys => [];
    public IReadOnlyList<string> GroupVersionKeysToInvalidate => [CacheKeys.GroupVersion("menus")];
}

internal sealed class CreateMenuCommandHandler(
    IIamUnitOfWork unitOfWork,
    IEffectiveModulePolicy policy,
    ILogger<CreateMenuCommandHandler> logger)
    : IRequestHandler<CreateMenuCommand, AppResponse<MenuResponse>>
{
    public async Task<AppResponse<MenuResponse>> Handle(CreateMenuCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var request = command.Request;
            var catalogError = await ValidateCatalogAsync(unitOfWork, policy, request.Placement, request.Icon, request.Url, request.RequiredPermissionKey, cancellationToken)
                .ConfigureAwait(false);
            if (catalogError is not null)
            {
                return AppResponses.Failure<MenuResponse>(catalogError);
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

            var key = Slugify(request.Title);
            var menu = MenuItem.Create(request.ParentId, request.DepartmentId, key, request.Title, request.Description, request.Url, request.Icon, request.Placement, request.RequiredPermissionKey, request.RequiredModule, request.DisplayOrder, command.UserId);
            var duplicate = await unitOfWork.MenuRepository
                .AnyAsync(existing => existing.Key == menu.Key, cancellationToken)
                .ConfigureAwait(false);

            if (duplicate)
            {
                return AppResponses.Conflict<MenuResponse>($"Menu key {menu.Key} already exists.");
            }

            await unitOfWork.MenuRepository.CreateAsync(menu, cancellationToken).ConfigureAwait(false);
            var saved = await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false) > 0;

            return saved ? AppResponses.Success("Menu created.", menu.ToMenuResponse()) : AppResponses.Failure<MenuResponse>("Menu create failed.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(CreateMenuCommandHandler), ex);
            throw;
        }
    }

    private static string Slugify(string value)
        => string.Join('-', value.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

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
