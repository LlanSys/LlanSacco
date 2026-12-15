namespace LS.Domain.Features.ControlPlane.Modules.Entities;

/// <summary>What a module catalogue entry describes. The numbers are stored, so never renumber them.</summary>
public enum ModuleCatalogueKind
{
    Page = 0,
    Permission = 1,
    RoleTemplate = 2
}
