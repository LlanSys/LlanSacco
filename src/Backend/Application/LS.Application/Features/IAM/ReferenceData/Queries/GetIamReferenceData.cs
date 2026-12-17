using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Utilities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.ReferenceData.Queries;

internal sealed class GetIamReferenceDataQueryHandler(
    IWorkspaceReferenceData referenceData,
    IEffectiveModulePolicy policy,
    ILogger<GetIamReferenceDataQueryHandler> logger)
    : IRequestHandler<GetIamReferenceDataQuery, AppResponse<IamReferenceDataResponse>>
{
    public async Task<AppResponse<IamReferenceDataResponse>> Handle(GetIamReferenceDataQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);

            async Task<IReadOnlyList<CatalogOptionResponse>> OptionsAsync(string catalogType) =>
            [
                .. (await referenceData.ListAsync(catalogType, cancellationToken).ConfigureAwait(false))
                    .Where(item => item.IsActive && (item.Url is null || access.PageModuleEnabled(item.Url)))
                    .Select(static item => new CatalogOptionResponse(item.Url ?? item.Key, item.Label, item.Description, item.ParentKey))
            ];

            var response = new IamReferenceDataResponse(
                await OptionsAsync(ReferenceCatalogTypes.PermissionContexts).ConfigureAwait(false),
                await OptionsAsync(ReferenceCatalogTypes.PermissionResources).ConfigureAwait(false),
                await OptionsAsync(ReferenceCatalogTypes.PermissionActions).ConfigureAwait(false),
                await OptionsAsync(ReferenceCatalogTypes.MenuPlacements).ConfigureAwait(false),
                await OptionsAsync(ReferenceCatalogTypes.MenuIcons).ConfigureAwait(false),
                await OptionsAsync(ReferenceCatalogTypes.MenuRoutes).ConfigureAwait(false));

            return AppResponses.Success("IAM reference data loaded.", response);
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(GetIamReferenceDataQueryHandler), ex);
            throw;
        }
    }
}
