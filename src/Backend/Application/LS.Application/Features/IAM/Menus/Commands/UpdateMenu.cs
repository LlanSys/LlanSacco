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

public sealed record UpdateMenuCommand(Guid Id, UpdateMenuRequest Request, string UserId)
    : IRequest<AppResponse<MenuResponse>>, ICacheInvalidatorRequest
{
    public IReadOnlyList<string> DirectInvalidationKeys => [CacheKeys.Entity("menus", Id.ToString())];
    public IReadOnlyList<string> GroupVersionKeysToInvalidate => [CacheKeys.GroupVersion("menus")];
}

internal sealed class UpdateMenuCommandHandler(
    IIamUnitOfWork unitOfWork,
    IEffectiveNavigation navigation,
    IWorkspaceReferenceData referenceData,
    IEffectiveModulePolicy policy,
    ILogger<UpdateMenuCommandHandler> logger)
    : IRequestHandler<UpdateMenuCommand, AppResponse<MenuResponse>>
{
    public async Task<AppResponse<MenuResponse>> Handle(UpdateMenuCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var request = command.Request;
            var rows = await navigation.GetAsync(cancellationToken).ConfigureAwait(false);
            if (rows.FirstOrDefault(row => row.Menu.Id == command.Id) is { Definition: not null } builtIn)
            {
                return await navigation.SaveOverrideAsync(builtIn, request, command.UserId, cancellationToken).ConfigureAwait(false);
            }

            var menu = await unitOfWork.MenuRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
            if (menu is null)
            {
                return AppResponses.NotFound<MenuResponse>("Menu not found.");
            }

            var placement = request.Placement.Trim();
            var error = await MenuEntryValidation.ValidateAsync(
                    referenceData, policy, menu, placement, request.Icon, request.Url, request.RequiredPermissionKey,
                    defaultPlacement: null, cancellationToken).ConfigureAwait(false)
                ?? MenuEntryValidation.ValidateParent(rows, menu, request.ParentId, request.DepartmentId, placement);
            if (error is not null)
            {
                return AppResponses.Failure<MenuResponse>(error);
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
}
