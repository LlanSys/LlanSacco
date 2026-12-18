using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Tenants.Queries;

internal sealed class GetRoleTemplateReviewsQueryHandler(IWorkspaceAdministratorAccess access)
    : IRequestHandler<GetRoleTemplateReviewsQuery, AppResponse<IReadOnlyList<RoleTemplateReviewResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<RoleTemplateReviewResponse>>> Handle(GetRoleTemplateReviewsQuery request, CancellationToken cancellationToken)
    {
        return AppResponses.Success(await access.ListTemplateReviewsAsync(cancellationToken).ConfigureAwait(false));
    }
}
