using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Permissions.Queries;

internal sealed class SearchPermissionsQueryHandler(
    IIamUnitOfWork unitOfWork,
    IEffectiveModulePolicy policy,
    ILogger<SearchPermissionsQueryHandler> logger)
    : IRequestHandler<SearchPermissionsQuery, AppResponse<PagedResponse<PermissionResponse, Guid>>>
{
    public async Task<AppResponse<PagedResponse<PermissionResponse, Guid>>> Handle(SearchPermissionsQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var request = query.SearchRequest;
            var pageSize = Math.Clamp(request.PageSize, 1, 50);

            bool Matches(string value) => string.IsNullOrWhiteSpace(request.GlobalSearch)
                || value.Contains(request.GlobalSearch.Trim(), StringComparison.OrdinalIgnoreCase);

            static bool Is(string? filter, string value) => string.IsNullOrWhiteSpace(filter)
                || string.Equals(filter.Trim(), value, StringComparison.OrdinalIgnoreCase);

            var permissions = (await WorkspacePermissions.ListAsync(unitOfWork, policy, cancellationToken).ConfigureAwait(false))
                .Where(permission => Matches(permission.Key) || Matches(permission.Context) || Matches(permission.Resource)
                    || Matches(permission.Action) || Matches(permission.Description))
                .Where(permission => Is(request.Context, permission.Context) && Is(request.Resource, permission.Resource))
                .Where(permission => !request.DepartmentId.HasValue || permission.DepartmentId is null || permission.DepartmentId == request.DepartmentId)
                .Where(permission => !request.IsActive.HasValue || permission.IsActive == request.IsActive)
                .ToList();

            var result = permissions.ToCursorPage(static permission => permission.Id, request.Cursor, pageSize,
                static page => page.OrderBy(static permission => permission.Context, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(static permission => permission.Resource, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(static permission => permission.Action, StringComparer.OrdinalIgnoreCase));

            return AppResponses.Success(result);
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(SearchPermissionsQueryHandler), ex);
            throw;
        }
    }
}
