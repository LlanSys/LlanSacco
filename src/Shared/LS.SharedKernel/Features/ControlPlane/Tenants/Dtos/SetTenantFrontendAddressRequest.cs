namespace LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

/// <summary>A tenant's dedicated UI origin, or null to clear it.</summary>
public sealed record SetTenantFrontendAddressRequest(string? Origin);
