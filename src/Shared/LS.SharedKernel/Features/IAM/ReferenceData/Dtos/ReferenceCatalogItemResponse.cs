namespace LS.SharedKernel.Features.IAM.ReferenceData.Dtos;

public sealed record ReferenceCatalogItemResponse(
    Guid Id,
    string CatalogType,
    string Key,
    string Label,
    string Description,
    string? ParentKey,
    string? Url,
    bool IsActive)
{
    /// <summary>The item comes with the application, so it has no id and cannot be changed.</summary>
    public bool IsBuiltIn { get; init; }
}
