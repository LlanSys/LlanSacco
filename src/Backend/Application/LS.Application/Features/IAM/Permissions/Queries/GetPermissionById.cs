using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Permissions.Queries;

internal sealed class GetPermissionByIdQueryHandler(
    IIamUnitOfWork unitOfWork,
    IEffectiveModulePolicy policy,
    ILogger<GetPermissionByIdQueryHandler> logger)
    : IRequestHandler<GetPermissionByIdQuery, AppResponse<PermissionResponse>>
{
    public async Task<AppResponse<PermissionResponse>> Handle(GetPermissionByIdQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var permission = (await WorkspacePermissions.ListAsync(unitOfWork, policy, cancellationToken).ConfigureAwait(false))
                .FirstOrDefault(permission => permission.Id == query.Id);

            return permission is null
                ? AppResponses.NotFound<PermissionResponse>("Permission not found.")
                : AppResponses.Success(permission);
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(GetPermissionByIdQueryHandler), ex);
            throw;
        }
    }
}
