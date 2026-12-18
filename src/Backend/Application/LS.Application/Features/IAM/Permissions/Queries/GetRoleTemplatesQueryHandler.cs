using LS.Application.Features.IAM.Permissions.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.IAM.Permissions.Queries;

internal sealed class GetRoleTemplatesQueryHandler(IRoleTemplates templates)
    : IRequestHandler<GetRoleTemplatesQuery, AppResponse<IReadOnlyList<RoleTemplateResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<RoleTemplateResponse>>> Handle(GetRoleTemplatesQuery request, CancellationToken cancellationToken)
        => AppResponses.Success(await templates.ListAsync(cancellationToken).ConfigureAwait(false));
}
