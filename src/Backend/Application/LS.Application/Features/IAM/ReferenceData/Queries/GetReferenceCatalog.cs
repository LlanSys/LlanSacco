using LS.Application.Utilities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.ReferenceData.Queries;

internal sealed class GetReferenceCatalogQueryHandler(IWorkspaceReferenceData referenceData, ILogger<GetReferenceCatalogQueryHandler> logger)
    : IRequestHandler<GetReferenceCatalogQuery, AppResponse<IReadOnlyList<ReferenceCatalogItemResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<ReferenceCatalogItemResponse>>> Handle(GetReferenceCatalogQuery query, CancellationToken cancellationToken)
    {
        try
        {
            if (!ReferenceCatalogTypes.All.Contains(query.CatalogType))
            {
                return AppResponses.Failure<IReadOnlyList<ReferenceCatalogItemResponse>>($"Catalog '{query.CatalogType}' is not supported.");
            }

            var items = await referenceData.ListAsync(query.CatalogType, cancellationToken).ConfigureAwait(false);

            return AppResponses.Success("Reference catalog loaded.", items);
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(GetReferenceCatalogQueryHandler), ex);
            throw;
        }
    }
}
