namespace LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

/// <summary>The person to invite as a tenant's administrator.</summary>
public sealed record InviteTenantAdministratorRequest(string Email, string FirstName, string LastName);
