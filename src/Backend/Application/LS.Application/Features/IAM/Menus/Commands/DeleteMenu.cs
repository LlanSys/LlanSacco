using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Menus.Commands;

public sealed record DeleteMenuCommand(Guid Id, string UserId)
    : IRequest<AppResponse<bool>>, ICacheInvalidatorRequest
{
    public IReadOnlyList<string> DirectInvalidationKeys => [CacheKeys.Entity("menus", Id.ToString())];
    public IReadOnlyList<string> GroupVersionKeysToInvalidate => [CacheKeys.GroupVersion("menus")];
}

internal sealed class DeleteMenuCommandHandler(
    IIamUnitOfWork unitOfWork,
    IEffectiveNavigation navigation,
    ILogger<DeleteMenuCommandHandler> logger)
    : IRequestHandler<DeleteMenuCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(DeleteMenuCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var rows = await navigation.GetAsync(cancellationToken).ConfigureAwait(false);
            if (rows.Any(row => row.Menu.Id == command.Id && row.Definition is not null))
            {
                return AppResponses.Failure<bool>("Built-in menus can't be deleted. Make this one inactive to hide it.");
            }

            var menu = await unitOfWork.MenuRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
            if (menu is null)
            {
                return AppResponses.NotFound<bool>("Menu not found.");
            }

            var hasChildren = rows.Any(row => row.Menu.ParentId == command.Id);

            if (hasChildren)
            {
                return AppResponses.Failure<bool>("This menu has child menu items. Move or delete the children first.");
            }

            menu.MarkAsDeleted(command.UserId);
            await unitOfWork.MenuRepository.UpdateAsync(menu, cancellationToken).ConfigureAwait(false);
            var saved = await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false) > 0;

            return saved ? AppResponses.Success("Menu deleted.", true) : AppResponses.Failure<bool>("Menu delete failed.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(DeleteMenuCommandHandler), ex);
            throw;
        }
    }
}
