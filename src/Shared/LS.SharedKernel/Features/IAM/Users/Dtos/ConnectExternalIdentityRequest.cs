namespace LS.SharedKernel.Features.IAM.Users.Dtos;

/// <summary>Asks to connect Microsoft or Google to the signed-in account, confirmed with the current password.</summary>
public sealed record ConnectExternalIdentityRequest(string Provider, string Password);
