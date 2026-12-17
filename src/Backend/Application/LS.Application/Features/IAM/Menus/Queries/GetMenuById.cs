using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Menus.Mappings;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Menus.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Menus.Queries;



internal sealed class GetMenuByIdQueryHandler(IEffectiveNavigation navigation, ILogger<GetMenuByIdQueryHandler> logger)
    : IRequestHandler<GetMenuByIdQuery, AppResponse<MenuResponse>>
{
    public async Task<AppResponse<MenuResponse>> Handle(GetMenuByIdQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var menu = (await navigation.GetAsync(cancellationToken).ConfigureAwait(false))
                .FirstOrDefault(row => row.Menu.Id == query.Id && row.Available);
            return menu is null
                ? AppResponses.NotFound<MenuResponse>("Menu not found.")
                : AppResponses.Success(menu.ToResponse());
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(GetMenuByIdQueryHandler), ex);
            throw;
        }
    }
}
