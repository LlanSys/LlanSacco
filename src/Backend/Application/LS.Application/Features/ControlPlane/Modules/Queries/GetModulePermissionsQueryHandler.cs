using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Queries;

internal sealed class GetModulePermissionsQueryHandler(IControlPlaneUnitOfWork unit)
    : IRequestHandler<GetModulePermissionsQuery, AppResponse<IReadOnlyList<CatalogueEntryResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<CatalogueEntryResponse>>> Handle(GetModulePermissionsQuery request, CancellationToken cancellationToken)
    {
        var entries = await unit.ModuleCatalogueRepository.ListAsync(
            query => query.Where(entry => entry.Kind == ModuleCatalogueKind.Permission).OrderBy(entry => entry.Title),
            cancellationToken).ConfigureAwait(false);

        return AppResponses.Success<IReadOnlyList<CatalogueEntryResponse>>([.. entries.Select(entry => entry.ToResponse())]);
    }
}
