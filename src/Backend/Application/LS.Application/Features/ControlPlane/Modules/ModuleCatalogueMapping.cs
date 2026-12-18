using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

namespace LS.Application.Features.ControlPlane.Modules;

internal static class ModuleCatalogueMapping
{
    public static CatalogueEntryResponse ToResponse(this ModuleCatalogueEntry entry) => new(
        entry.Id, entry.ModuleKey, entry.Key, entry.Kind.ToString(), entry.Title, entry.Description, entry.Path, entry.Icon,
        entry.Placement, entry.DisplayOrder, entry.ShowInNavigation, entry.PermissionKeys, entry.OptionalPermissionKeys,
        entry.FeatureFlag, entry.IsActive, entry.Version);
}
