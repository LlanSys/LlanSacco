namespace LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

public enum ModuleLifecycleAction
{
    Disable = 0,
    Enable = 1,

    /// <summary>Withdraws the module for good.</summary>
    Retire = 2
}
