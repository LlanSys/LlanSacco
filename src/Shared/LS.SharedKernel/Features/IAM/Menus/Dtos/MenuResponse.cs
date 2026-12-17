namespace LS.SharedKernel.Features.IAM.Menus.Dtos;

public sealed record MenuResponse(
    Guid Id,
    Guid? ParentId,
    Guid? DepartmentId,
    string Key,
    string Title,
    string Description,
    string Url,
    string Icon,
    string Placement,
    string? RequiredPermissionKey,
    string? RequiredModule,
    int DisplayOrder,
    bool IsActive,
    IReadOnlyList<MenuResponse> Children)
{
    /// <summary>The entry comes from a module. The workspace can change how it is shown, but not which page it opens.</summary>
    public bool IsBuiltIn { get; init; }

    /// <summary>The workspace changed this built-in entry.</summary>
    public bool IsOverride { get; init; }

    /// <summary>Send this back as <see cref="UpdateMenuRequest.ExpectedVersion"/>, so one person's change does not undo another's.</summary>
    public int OverrideVersion { get; init; }
}
