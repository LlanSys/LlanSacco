namespace LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

/// <summary>
/// The workspace (tenant) a UI address belongs to. <see cref="IsFrontendBound"/> is true when the address is the
/// tenant's dedicated origin, so every request from that UI runs in that tenant.
/// </summary>
public sealed record WorkspaceInfoResponse(Guid TenantId, string Identifier, string DisplayName, bool IsFrontendBound);
