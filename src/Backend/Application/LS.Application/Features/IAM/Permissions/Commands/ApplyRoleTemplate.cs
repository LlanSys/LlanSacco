using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Permissions.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;

namespace LS.Application.Features.IAM.Permissions.Commands;

public sealed record ApplyRoleTemplateCommand(ApplyRoleTemplateRequest Request)
    : IRequest<AppResponse<AdminRoleListResponse>>, INoCacheInvalidation;

internal sealed class ApplyRoleTemplateCommandHandler(IRoleTemplates templates)
    : IRequestHandler<ApplyRoleTemplateCommand, AppResponse<AdminRoleListResponse>>
{
    public Task<AppResponse<AdminRoleListResponse>> Handle(ApplyRoleTemplateCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return templates.ApplyAsync(command.Request, cancellationToken);
    }
}
