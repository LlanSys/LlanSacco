using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Queries;

/// <summary>A module's feature flags: the platform defaults and the workspaces' own settings.</summary>
public sealed record GetModuleFlagsQuery(string ModuleKey) : IRequest<AppResponse<IReadOnlyList<ModuleFlagResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Flags decide what people can use, so a change must show at once.";
}
