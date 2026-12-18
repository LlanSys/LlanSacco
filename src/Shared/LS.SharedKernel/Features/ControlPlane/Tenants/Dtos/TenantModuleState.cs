namespace LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

public enum TenantModuleState
{
    /// <summary>The workspace does not have the module.</summary>
    NotEnabled = 0,
    Working = 1,

    /// <summary>The workspace has the module, but something else keeps it from working.</summary>
    Stopped = 2,
    Ended = 3
}
