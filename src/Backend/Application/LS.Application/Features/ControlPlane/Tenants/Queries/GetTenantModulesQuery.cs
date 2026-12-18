using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Tenants.Queries;

/// <summary>Every module for one workspace: whether it has it, until when, and what keeps it from working.</summary>
public sealed record GetTenantModulesQuery(Guid TenantId) : IRequest<AppResponse<IReadOnlyList<TenantModuleResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The operator changes modules against what the workspace has now.";
}
