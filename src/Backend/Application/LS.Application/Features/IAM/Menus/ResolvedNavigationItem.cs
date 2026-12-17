using LS.Application.Features.IAM.Menus.Mappings;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.SharedKernel.Features.IAM.Menus.Dtos;

namespace LS.Application.Features.IAM.Menus;

/// <summary>
/// One navigation entry as the workspace sees it. <paramref name="Definition"/> is the module page of a built-in entry and
/// null for an entry the workspace added. <paramref name="Available"/> is false while the entry's module is off.
/// </summary>
public sealed record ResolvedNavigationItem(MenuItem Menu, ModuleCatalogueEntry? Definition, bool Available, bool IsOverride, int OverrideVersion)
{
    public MenuResponse ToResponse() => Menu.ToMenuResponse() with
    {
        IsBuiltIn = Definition is not null,
        IsOverride = IsOverride,
        OverrideVersion = OverrideVersion
    };
}
