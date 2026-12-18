namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

/// <summary>A new role template. Every workspace with the module receives a role with this title.</summary>
public sealed record CreateRoleTemplateRequest(
    string Title,
    string Description,
    IReadOnlyList<string> PermissionKeys,
    IReadOnlyList<string> OptionalPermissionKeys);
