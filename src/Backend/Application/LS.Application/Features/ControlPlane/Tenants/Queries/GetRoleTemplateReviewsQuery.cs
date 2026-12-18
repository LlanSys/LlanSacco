using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Tenants.Queries;

/// <summary>The workspaces whose administrators still have role templates to apply.</summary>
public sealed record GetRoleTemplateReviewsQuery : IRequest<AppResponse<IReadOnlyList<RoleTemplateReviewResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Administrators apply templates at any time.";
}
