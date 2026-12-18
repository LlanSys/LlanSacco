namespace LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

/// <summary>What one role gains. <paramref name="IsNew"/> means enabling the module creates the role, so nobody holds it yet.</summary>
public sealed record ModuleRoleGainResponse(string RoleName, bool IsNew, IReadOnlyList<string> Permissions);
