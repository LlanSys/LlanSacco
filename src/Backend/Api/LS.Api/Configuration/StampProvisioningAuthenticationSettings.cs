namespace LS.Api.Configuration;

/// <summary>
/// Pins the GitHub Actions OIDC identity that may report an isolated-stamp provisioning result.
/// Every value must match the signed token exactly; see docs/development/deployment.md.
/// </summary>
internal sealed class StampProvisioningAuthenticationSettings
{
    public const string SectionName = "ControlPlane:Provisioning:Authentication";

    public bool Enabled { get; init; }
    public string Audience { get; init; } = "urn:llansacco:provisioning";
    public string Repository { get; init; } = string.Empty;
    public string RepositoryId { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Ref { get; init; } = "refs/heads/main";
}
