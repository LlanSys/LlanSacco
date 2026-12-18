using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;

namespace LS.UI.Blazor.Features.ControlPlane.Modules.Contracts;

internal interface IModuleService
{
    Task<AppResponse<List<ModuleResponse>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<AppResponse<bool>> SaveAsync(Guid id, SaveModuleRequest request, CancellationToken cancellationToken = default);
    Task<AppResponse<bool>> ChangeLifecycleAsync(Guid id, ModuleLifecycleRequest request, CancellationToken cancellationToken = default);
    Task<AppResponse<List<CatalogueEntryResponse>>> GetPermissionsAsync(CancellationToken cancellationToken = default);
    Task<AppResponse<List<CatalogueEntryResponse>>> GetCatalogueAsync(string moduleKey, CancellationToken cancellationToken = default);
    Task<AppResponse<CatalogueEntryResponse>> SaveCatalogueEntryAsync(string moduleKey, Guid id, SaveCatalogueEntryRequest request, CancellationToken cancellationToken = default);
    Task<AppResponse<CatalogueEntryResponse>> CreateRoleTemplateAsync(string moduleKey, CreateRoleTemplateRequest request, CancellationToken cancellationToken = default);
    Task<AppResponse<List<ModuleFlagResponse>>> GetFlagsAsync(string moduleKey, CancellationToken cancellationToken = default);
    Task<AppResponse<bool>> SaveFlagAsync(string moduleKey, SaveModuleFlagRequest request, CancellationToken cancellationToken = default);
}
