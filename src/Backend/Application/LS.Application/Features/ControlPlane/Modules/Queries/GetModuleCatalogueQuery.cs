using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Queries;

/// <summary>The pages, permissions and role templates of one module.</summary>
public sealed record GetModuleCatalogueQuery(string ModuleKey) : IRequest<AppResponse<IReadOnlyList<CatalogueEntryResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "An operator edits the catalogue and must see the saved version.";
}
