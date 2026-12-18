using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Permissions.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.IAM.Permissions.Queries;

/// <summary>The role templates this workspace can apply, and which of its roles use them.</summary>
public sealed record GetRoleTemplatesQuery : IRequest<AppResponse<IReadOnlyList<RoleTemplateResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "An administrator compares each template with their roles as they are now.";
}
