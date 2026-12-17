using System.Collections.ObjectModel;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Menus.Mappings;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Menus.Dtos;
using LS.SharedKernel.Extensions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Menus.Queries;



internal sealed class SearchMenusQueryHandler(IEffectiveNavigation navigation, ILogger<SearchMenusQueryHandler> logger)
    : IRequestHandler<SearchMenusQuery, AppResponse<PagedResponse<MenuResponse, Guid>>>
{
    public async Task<AppResponse<PagedResponse<MenuResponse, Guid>>> Handle(SearchMenusQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var request = query.SearchRequest;
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            bool Matches(string value) => string.IsNullOrWhiteSpace(request.GlobalSearch)
                || value.Contains(request.GlobalSearch.Trim(), StringComparison.OrdinalIgnoreCase);

            var menus = (await navigation.GetAsync(cancellationToken).ConfigureAwait(false))
                .Where(static row => row.Available)
                .Select(static row => row.ToResponse())
                .Where(menu => Matches(menu.Key) || Matches(menu.Title) || Matches(menu.Description) || Matches(menu.Url))
                .Where(menu => string.IsNullOrWhiteSpace(request.Placement) || string.Equals(menu.Placement, request.Placement.Trim(), StringComparison.OrdinalIgnoreCase))
                .Where(menu => !request.ParentId.HasValue || menu.ParentId == request.ParentId)
                .Where(menu => !request.DepartmentId.HasValue || menu.DepartmentId == request.DepartmentId)
                .Where(menu => !request.IsActive.HasValue || menu.IsActive == request.IsActive)
                .ToList();

            var result = menus.ToCursorPage(static menu => menu.Id, request.Cursor, pageSize,
                static page => page.OrderBy(static menu => menu.Placement, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(static menu => menu.Title, StringComparer.OrdinalIgnoreCase));

            return AppResponses.Success(result);
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(SearchMenusQueryHandler), ex);
            throw;
        }
    }
}
