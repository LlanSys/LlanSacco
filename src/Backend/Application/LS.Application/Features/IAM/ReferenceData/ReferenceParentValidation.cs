using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;

namespace LS.Application.Features.IAM.ReferenceData;

/// <summary>Checks the context of a resource and the placement and URL of a route. Returns a message, or null.</summary>
internal static class ReferenceParentValidation
{
    public static async Task<string?> ValidateAsync(
        IWorkspaceReferenceData referenceData, string catalogType, ReferenceCatalogItemRequest request, CancellationToken cancellationToken)
    {
        if (catalogType.Equals(ReferenceCatalogTypes.PermissionResources, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(request.ParentKey))
            {
                return "Permission resource requires a permission context.";
            }

            return await referenceData.ContainsAsync(ReferenceCatalogTypes.PermissionContexts, request.ParentKey, null, cancellationToken).ConfigureAwait(false)
                ? null
                : $"Permission context '{request.ParentKey}' is not registered.";
        }

        if (catalogType.Equals(ReferenceCatalogTypes.MenuRoutes, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(request.ParentKey) || string.IsNullOrWhiteSpace(request.Url))
            {
                return "Menu route requires a placement and URL.";
            }

            return await referenceData.ContainsAsync(ReferenceCatalogTypes.MenuPlacements, request.ParentKey, null, cancellationToken).ConfigureAwait(false)
                ? null
                : $"Menu placement '{request.ParentKey}' is not registered.";
        }

        return null;
    }
}
