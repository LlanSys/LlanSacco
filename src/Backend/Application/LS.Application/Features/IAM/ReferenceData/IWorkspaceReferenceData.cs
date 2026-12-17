using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;

namespace LS.Application.Features.IAM.ReferenceData;

/// <summary>
/// The choices a workspace has when it makes a permission or a menu: those that come with the application, and those it
/// added itself. See <see cref="ReferenceCatalogTypes"/> for the catalogues.
/// </summary>
public interface IWorkspaceReferenceData
{
    /// <summary>Every item, the workspace's own first choice when it has one with the same key. Inactive items are included.</summary>
    Task<IReadOnlyList<ReferenceCatalogItemResponse>> ListAsync(string catalogType, CancellationToken cancellationToken);

    /// <summary>True when an active item has this key, ignoring case. A null <paramref name="parentKey"/> matches any parent.</summary>
    Task<bool> ContainsAsync(string catalogType, string key, string? parentKey, CancellationToken cancellationToken);
}
