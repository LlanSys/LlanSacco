namespace LS.Infrastructure.Configuration;

/// <summary>Claims the external sign-in handlers add after validating a provider's ID token.</summary>
public static class ExternalSignInClaims
{
    /// <summary>The issuer of the validated ID token. With <c>sub</c> it keys the external login.</summary>
    public const string ValidatedIssuer = "ls_validated_issuer";
}
