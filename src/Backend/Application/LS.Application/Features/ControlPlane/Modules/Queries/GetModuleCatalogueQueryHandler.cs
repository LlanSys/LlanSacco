using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Shared;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Queries;

internal sealed class GetModuleCatalogueQueryHandler(IControlPlaneUnitOfWork unit)
    : IRequestHandler<GetModuleCatalogueQuery, AppResponse<IReadOnlyList<CatalogueEntryResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<CatalogueEntryResponse>>> Handle(GetModuleCatalogueQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var key = ModuleKeys.Normalize(request.ModuleKey);
        var entries = await unit.ModuleCatalogueRepository.ListAsync(
            query => query.Where(entry => entry.ModuleKey == key).OrderBy(entry => entry.DisplayOrder).ThenBy(entry => entry.Title),
            cancellationToken).ConfigureAwait(false);

        return AppResponses.Success<IReadOnlyList<CatalogueEntryResponse>>([.. entries.Select(entry => entry.ToResponse())]);
    }
}
