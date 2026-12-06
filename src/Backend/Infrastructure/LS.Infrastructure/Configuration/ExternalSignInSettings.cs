namespace LS.Infrastructure.Configuration;

/// <summary>
/// Where external sign-in runs. <see cref="PublicApiOrigin"/> is the API address the browser and the identity
/// provider use for callbacks; <see cref="ClientOrigins"/> are the shared UI origins a sign-in may return to (a
/// tenant's own UI address is always accepted for that tenant). Ported from StarterTemplate.
/// </summary>
public sealed class ExternalSignInSettings
{
    public const string SectionName = "ExternalSignIn";

    public string PublicApiOrigin { get; init; } = string.Empty;
    public string[] ClientOrigins { get; init; } = [];

    /// <summary>
    /// Microsoft and Google sign-in and Connect only work for people from a directory or domain bound to the
    /// workspace. On by default; an environment may turn it off only while its workspaces bind their directories.
    /// </summary>
    public bool RequireDirectoryBinding { get; init; } = true;
}
