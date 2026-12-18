namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

/// <summary>
/// A role template the workspace can apply now. <paramref name="Permissions"/> are the ones it gives now, and
/// <paramref name="LaterPermissions"/> the ones it adds when their module is enabled; both are titles for people.
/// <paramref name="Roles"/> are the workspace's roles linked to the template.
/// </summary>
public sealed record RoleTemplateResponse(
    string Key,
    string Title,
    string Description,
    int Version,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> LaterPermissions,
    IReadOnlyList<RoleTemplateUseResponse> Roles)
{
    /// <summary>Roles the template was never applied to, or whose template has changed since, and that would gain from it.</summary>
    public IEnumerable<RoleTemplateUseResponse> RolesToReview()
        => Roles.Where(role => role.AppliedVersion < Version && role.MissingPermissions.Count > 0);
}
