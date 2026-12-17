using LS.SharedKernel.Features.ControlPlane.Modules;
using Microsoft.AspNetCore.Authorization;

namespace LS.UI.Blazor.Components.Security;

/// <summary>
/// Opens a page that needs no permission, such as member self-service, only in workspaces that can use its module. Pages
/// with a permission need no such attribute: the session holds only permissions whose module the workspace can use.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireModuleAccessAttribute(string moduleKey) : AuthorizeAttribute(PolicyFor(moduleKey))
{
    public string ModuleKey { get; } = moduleKey;

    /// <summary>The claim the session carries for each module the workspace can use.</summary>
    public const string ClaimType = "module";

    /// <summary>The authorization policy of a deployed module. Another key is a mistake, so it throws.</summary>
    public static string PolicyFor(string moduleKey) => DeployedModuleManifest.Modules.Contains(moduleKey)
        ? $"module:{moduleKey}"
        : throw new ArgumentException($"'{moduleKey}' is not a deployed module.", nameof(moduleKey));
}
