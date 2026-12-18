using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Queries;

/// <summary>Every module of the platform, with the workspaces that have it.</summary>
public sealed record GetModulesQuery : IRequest<AppResponse<IReadOnlyList<ModuleResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "An operator must see a module change in the next read.";
}
