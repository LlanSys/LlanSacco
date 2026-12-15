using LS.SharedKernel.Features.ControlPlane.Modules;

namespace LS.Application.Features.ControlPlane.Modules;

/// <summary>Which module's code provides a page.</summary>
public static class ModulePageBindings
{
    public static bool IsImplemented(string path, string module)
        => DeployedModuleManifest.Pages.TryGetValue(path, out var owner) && string.Equals(owner, module, StringComparison.OrdinalIgnoreCase);

    public static string? Owner(string path) => DeployedModuleManifest.Pages.GetValueOrDefault(path);
}
