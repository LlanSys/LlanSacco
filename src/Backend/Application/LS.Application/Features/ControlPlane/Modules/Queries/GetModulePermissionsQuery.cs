using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Queries;

/// <summary>The permissions of every module, to choose from in a role template.</summary>
public sealed record GetModulePermissionsQuery : IRequest<AppResponse<IReadOnlyList<CatalogueEntryResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "An operator must not add a permission that was just switched off.";
}
