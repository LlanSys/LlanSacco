namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

/// <summary>
/// A product module as operators see it. <paramref name="Dependencies"/> are the names of the modules it needs, and
/// <paramref name="Dependents"/> the names of those that stop without it, directly or through another module.
/// <paramref name="Workspaces"/> counts the workspaces that have it now.
/// </summary>
public sealed record ModuleResponse(
    Guid Id,
    string Key,
    string Name,
    string Description,
    bool IsActive,
    bool IsRetired,
    bool IsEssential,
    bool IsImplemented,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> Dependents,
    int Workspaces);
