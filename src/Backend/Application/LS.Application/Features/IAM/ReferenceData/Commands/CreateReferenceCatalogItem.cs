using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.ReferenceData.Mappings;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.ReferenceData.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.ReferenceData.Commands;

public sealed record CreateReferenceCatalogItemCommand(string CatalogType, ReferenceCatalogItemRequest Request, string UserId)
    : IRequest<AppResponse<ReferenceCatalogItemResponse>>, ICacheInvalidatorRequest
{
    public IReadOnlyList<string> GroupVersionKeysToInvalidate => [CacheKeys.GroupVersion("iam-reference-data")];
}

internal sealed class CreateReferenceCatalogItemCommandHandler(
    IIamUnitOfWork unitOfWork,
    IWorkspaceReferenceData referenceData,
    ILogger<CreateReferenceCatalogItemCommandHandler> logger)
    : IRequestHandler<CreateReferenceCatalogItemCommand, AppResponse<ReferenceCatalogItemResponse>>
{
    public async Task<AppResponse<ReferenceCatalogItemResponse>> Handle(CreateReferenceCatalogItemCommand command, CancellationToken cancellationToken)
    {
        try
        {
            if (!ReferenceCatalogTypes.All.Contains(command.CatalogType))
            {
                return AppResponses.Failure<ReferenceCatalogItemResponse>($"Catalog '{command.CatalogType}' is not supported.");
            }

            var duplicate = await KeyExistsAsync(command.CatalogType, command.Request.Key, command.Request.ParentKey, cancellationToken)
                .ConfigureAwait(false);
            if (duplicate)
            {
                return AppResponses.Conflict<ReferenceCatalogItemResponse>($"Catalog key '{command.Request.Key}' already exists.");
            }

            var validationError = await ReferenceParentValidation.ValidateAsync(referenceData, command.CatalogType, command.Request, cancellationToken).ConfigureAwait(false);
            if (validationError is not null)
            {
                return AppResponses.Failure<ReferenceCatalogItemResponse>(validationError);
            }

            ReferenceCatalogItemResponse response = command.CatalogType.ToLowerInvariant() switch
            {
                ReferenceCatalogTypes.PermissionContexts => await CreatePermissionContextAsync(command, cancellationToken).ConfigureAwait(false),
                ReferenceCatalogTypes.PermissionResources => await CreatePermissionResourceAsync(command, cancellationToken).ConfigureAwait(false),
                ReferenceCatalogTypes.PermissionActions => await CreatePermissionActionAsync(command, cancellationToken).ConfigureAwait(false),
                ReferenceCatalogTypes.MenuPlacements => await CreateMenuPlacementAsync(command, cancellationToken).ConfigureAwait(false),
                ReferenceCatalogTypes.MenuIcons => await CreateMenuIconAsync(command, cancellationToken).ConfigureAwait(false),
                ReferenceCatalogTypes.MenuRoutes => await CreateMenuRouteAsync(command, cancellationToken).ConfigureAwait(false),
                _ => throw new InvalidOperationException($"Unsupported catalog {command.CatalogType}.")
            };

            var saved = await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false) > 0;
            return saved
                ? AppResponses.Success("Reference catalog item created.", response)
                : AppResponses.Failure<ReferenceCatalogItemResponse>("Reference catalog item create failed.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(CreateReferenceCatalogItemCommandHandler), ex);
            throw;
        }
    }

    private async Task<ReferenceCatalogItemResponse> CreatePermissionContextAsync(CreateReferenceCatalogItemCommand command, CancellationToken cancellationToken)
    {
        var item = PermissionContext.Create(command.Request.Key, command.Request.Label, command.Request.Description, command.UserId);
        await unitOfWork.PermissionContextRepository.CreateAsync(item, cancellationToken).ConfigureAwait(false);
        return item.ToResponse();
    }

    private async Task<ReferenceCatalogItemResponse> CreatePermissionResourceAsync(CreateReferenceCatalogItemCommand command, CancellationToken cancellationToken)
    {
        var item = PermissionResource.Create(command.Request.Key, command.Request.Label, command.Request.ParentKey ?? string.Empty, command.Request.Description, command.UserId);
        await unitOfWork.PermissionResourceRepository.CreateAsync(item, cancellationToken).ConfigureAwait(false);
        return item.ToResponse();
    }

    private async Task<ReferenceCatalogItemResponse> CreatePermissionActionAsync(CreateReferenceCatalogItemCommand command, CancellationToken cancellationToken)
    {
        var item = PermissionAction.Create(command.Request.Key, command.Request.Label, command.Request.Description, command.UserId);
        await unitOfWork.PermissionActionRepository.CreateAsync(item, cancellationToken).ConfigureAwait(false);
        return item.ToResponse();
    }

    private async Task<ReferenceCatalogItemResponse> CreateMenuPlacementAsync(CreateReferenceCatalogItemCommand command, CancellationToken cancellationToken)
    {
        var item = MenuPlacement.Create(command.Request.Key, command.Request.Label, command.Request.Description, command.UserId);
        await unitOfWork.MenuPlacementRepository.CreateAsync(item, cancellationToken).ConfigureAwait(false);
        return item.ToResponse();
    }

    private async Task<ReferenceCatalogItemResponse> CreateMenuIconAsync(CreateReferenceCatalogItemCommand command, CancellationToken cancellationToken)
    {
        var item = MenuIcon.Create(command.Request.Key, command.Request.Label, command.Request.Description, command.UserId);
        await unitOfWork.MenuIconRepository.CreateAsync(item, cancellationToken).ConfigureAwait(false);
        return item.ToResponse();
    }

    private async Task<ReferenceCatalogItemResponse> CreateMenuRouteAsync(CreateReferenceCatalogItemCommand command, CancellationToken cancellationToken)
    {
        var item = MenuRoute.Create(command.Request.Key, command.Request.Label, command.Request.Url ?? string.Empty, command.Request.ParentKey ?? string.Empty, command.Request.Description, command.UserId);
        await unitOfWork.MenuRouteRepository.CreateAsync(item, cancellationToken).ConfigureAwait(false);
        return item.ToResponse();
    }

    private async Task<bool> KeyExistsAsync(string catalogType, string key, string? parentKey, CancellationToken cancellationToken)
    {
        var separator = catalogType.Equals(ReferenceCatalogTypes.MenuRoutes, StringComparison.OrdinalIgnoreCase) ? '-' : '_';
        var candidate = key.Trim().Replace(' ', separator);
        var isResource = catalogType.Equals(ReferenceCatalogTypes.PermissionResources, StringComparison.OrdinalIgnoreCase);

        return (await referenceData.ListAsync(catalogType, cancellationToken).ConfigureAwait(false)).Any(item =>
            (string.Equals(item.Key, candidate, StringComparison.OrdinalIgnoreCase) || string.Equals(item.Key, key.Trim(), StringComparison.OrdinalIgnoreCase))
            && (!isResource || string.Equals(item.ParentKey, parentKey?.Trim(), StringComparison.OrdinalIgnoreCase)));
    }
}
