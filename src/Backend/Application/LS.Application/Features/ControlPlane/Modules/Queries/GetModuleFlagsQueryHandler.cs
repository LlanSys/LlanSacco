using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Shared;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Queries;

internal sealed class GetModuleFlagsQueryHandler(IControlPlaneUnitOfWork unit)
    : IRequestHandler<GetModuleFlagsQuery, AppResponse<IReadOnlyList<ModuleFlagResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<ModuleFlagResponse>>> Handle(GetModuleFlagsQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var key = ModuleKeys.Normalize(request.ModuleKey);
        var flags = await unit.ModuleFeatureFlagRepository.ListAsync(
            query => query.Where(flag => flag.ModuleKey == key), cancellationToken).ConfigureAwait(false);
        var ids = flags.Select(flag => flag.ScopeTenantId).Distinct().ToArray();
        var names = (await unit.TenantRepository.ListAsync(
                query => query.Where(tenant => ids.Contains(tenant.Id)).Select(tenant => new { tenant.Id, tenant.DisplayName }),
                cancellationToken).ConfigureAwait(false))
            .ToDictionary(tenant => tenant.Id, tenant => tenant.DisplayName);

        return AppResponses.Success<IReadOnlyList<ModuleFlagResponse>>([.. flags
            .Select(flag => new ModuleFlagResponse(flag.ScopeTenantId, names.GetValueOrDefault(flag.ScopeTenantId), flag.Key, flag.Name, flag.IsEnabled))
            .OrderBy(flag => flag.Key, StringComparer.Ordinal)
            .ThenBy(flag => flag.WorkspaceName, StringComparer.Ordinal)]);
    }
}
