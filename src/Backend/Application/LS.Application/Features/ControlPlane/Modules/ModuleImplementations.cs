using LS.SharedKernel.Features.ControlPlane.Modules;

namespace LS.Application.Features.ControlPlane.Modules;

/// <summary>Whether this deployment contains the code of a module.</summary>
public static class ModuleImplementations
{
    public static bool Contains(string key) => DeployedModuleManifest.Modules.Contains(key);
}
