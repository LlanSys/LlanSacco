using System.Text.RegularExpressions;
using LS.SharedKernel.Features.ControlPlane.Modules;

namespace LS.Tests.Architecture;

/// <summary>Every page belongs to a module, or is listed here as part of the platform or sign-in.</summary>
public sealed partial class ModulePageTests
{
    private static readonly string[] PlatformPaths = ["/", "/error", "/not-found", "/profile"];
    private static readonly string[] PlatformSections = ["/control-panel", "/iam"];

    [Fact]
    public void Every_page_has_an_owner_module()
    {
        var unowned = PageRoutes().Where(route => !IsPlatform(route) && !HasOwner(route)).ToArray();

        Assert.True(unowned.Length == 0, $"Add these pages to DeployedModuleManifest.Pages: {string.Join(", ", unowned)}");
    }

    [Fact]
    public void Every_listed_page_exists_and_names_a_deployed_module()
    {
        var routes = PageRoutes().ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Empty(DeployedModuleManifest.Pages.Keys.Where(path => !routes.Contains(path)));
        Assert.Empty(DeployedModuleManifest.Pages.Values.Where(module => !DeployedModuleManifest.Modules.Contains(module)));
    }

    private static string[] PageRoutes()
    {
        var frontend = Path.Combine(AssemblyReferences.RepoRoot, "src", "Frontend");
        var routes = Directory.EnumerateFiles(frontend, "*.razor", SearchOption.AllDirectories)
            .SelectMany(path => PageDirective().Matches(File.ReadAllText(path)))
            .Select(match => match.Groups["route"].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.NotEmpty(routes);
        return routes;
    }

    private static bool IsPlatform(string route) => PlatformPaths.Contains(route, StringComparer.OrdinalIgnoreCase)
        || PlatformSections.Any(section => route.Equals(section, StringComparison.OrdinalIgnoreCase)
            || route.StartsWith(section + "/", StringComparison.OrdinalIgnoreCase));

    // A page without parameters must be listed itself. A detail page may take the module of a listed parent path.
    private static bool HasOwner(string route)
    {
        var parameter = route.IndexOf("/{", StringComparison.Ordinal);

        if (parameter < 0)
        {
            return DeployedModuleManifest.Pages.ContainsKey(route);
        }

        for (var path = route[..parameter]; path.Length > 0; path = path[..path.LastIndexOf('/')])
        {
            if (DeployedModuleManifest.Pages.ContainsKey(path))
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex("""^\s*@page\s+"(?<route>[^"]+)""", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex PageDirective();
}
