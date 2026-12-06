namespace LS.SharedKernel.Features.IAM.Users.Dtos;

/// <summary>An external sign-in provider enabled on this deployment: its scheme (EntraId, Google) and display name.</summary>
public sealed record SsoProviderResponse(string Scheme, string DisplayName);
