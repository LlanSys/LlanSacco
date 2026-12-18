using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Tenants.Queries;

/// <summary>Lists the workspace roles that gain permissions if the module is enabled. Changes nothing.</summary>
public sealed record PreviewTenantModuleQuery(Guid TenantId, string ModuleKey)
    : IRequest<AppResponse<ModuleAccessPreviewResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The operator confirms a permission change against the roles as they are now.";
}
