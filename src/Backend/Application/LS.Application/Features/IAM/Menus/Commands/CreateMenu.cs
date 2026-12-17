using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Menus.Mappings;
using LS.Application.Features.IAM.ReferenceData;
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
    IEffectiveNavigation navigation,
    IWorkspaceReferenceData referenceData,
    IEffectiveModulePolicy policy,
    ILogger<CreateMenuCommandHandler> logger)
    : IRequestHandler<CreateMenuCommand, AppResponse<MenuResponse>>
{
    public async Task<AppResponse<MenuResponse>> Handle(CreateMenuCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var request = command.Request;
            var placement = request.Placement.Trim();
            var rows = await navigation.GetAsync(cancellationToken).ConfigureAwait(false);
            var error = await MenuEntryValidation.ValidateAsync(
                    referenceData, policy, current: null, placement, request.Icon, request.Url, request.RequiredPermissionKey,
                    defaultPlacement: null, cancellationToken).ConfigureAwait(false)
                ?? MenuEntryValidation.ValidateParent(rows, current: null, request.ParentId, request.DepartmentId, placement);
            if (error is not null)
            {
                return AppResponses.Failure<MenuResponse>(error);
            }

            var key = Slugify(request.Title);
            var menu = MenuItem.Create(request.ParentId, request.DepartmentId, key, request.Title, request.Description, request.Url, request.Icon, request.Placement, request.RequiredPermissionKey, request.RequiredModule, request.DisplayOrder, command.UserId);
            var duplicate = rows.Any(row => string.Equals(row.Menu.Key, menu.Key, StringComparison.Ordinal));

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
}
