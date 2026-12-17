using LS.Application.Features.IAM.ReferenceData;

namespace LS.Application.Features.IAM.Permissions;

/// <summary>Checks that a permission is made of a context, resource and action the workspace has. Returns a message, or null.</summary>
internal static class PermissionPartsValidation
{
    public static async Task<string?> ValidateAsync(
        IWorkspaceReferenceData referenceData, string context, string resource, string action, CancellationToken cancellationToken)
    {
        if (!await referenceData.ContainsAsync(ReferenceCatalogTypes.PermissionContexts, context, null, cancellationToken).ConfigureAwait(false))
        {
            return $"Permission context '{context}' is not registered.";
        }

        if (!await referenceData.ContainsAsync(ReferenceCatalogTypes.PermissionResources, Segment(resource), context, cancellationToken).ConfigureAwait(false))
        {
            return $"Permission resource '{resource}' is not registered for context '{context}'.";
        }

        return await referenceData.ContainsAsync(ReferenceCatalogTypes.PermissionActions, Segment(action), null, cancellationToken).ConfigureAwait(false)
            ? null
            : $"Permission action '{action}' is not registered.";
    }

    private static string Segment(string value) => value.Trim().Replace(' ', '_');
}
