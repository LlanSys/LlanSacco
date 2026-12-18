using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using LS.UI.Blazor.Features.ControlPlane.Modules.Contracts;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;

namespace LS.UI.Blazor.Features.ControlPlane.Modules.Implementations;

internal sealed class ModuleService(IBackendApiClient client) : IModuleService
{
    private const string BasePath = "api/v1/control-plane/modules";

    public async Task<AppResponse<List<ModuleResponse>>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<List<ModuleResponse>>(
            HttpMethod.Get,
            BasePath,
            requiresAuthentication: true,
            unavailableMessage: "Unable to retrieve modules.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<bool>> SaveAsync(Guid id, SaveModuleRequest request, CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<bool>(
            HttpMethod.Put,
            $"{BasePath}/{id}",
            request: request,
            requiresAuthentication: true,
            unavailableMessage: "Unable to save the module.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<bool>> ChangeLifecycleAsync(Guid id, ModuleLifecycleRequest request, CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<bool>(
            HttpMethod.Post,
            $"{BasePath}/{id}/lifecycle",
            request: request,
            requiresAuthentication: true,
            unavailableMessage: "Unable to change the module.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<List<CatalogueEntryResponse>>> GetPermissionsAsync(CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<List<CatalogueEntryResponse>>(
            HttpMethod.Get,
            $"{BasePath}/permissions",
            requiresAuthentication: true,
            unavailableMessage: "Unable to retrieve permissions.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<List<CatalogueEntryResponse>>> GetCatalogueAsync(string moduleKey, CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<List<CatalogueEntryResponse>>(
            HttpMethod.Get,
            $"{BasePath}/{Uri.EscapeDataString(moduleKey)}/catalogue",
            requiresAuthentication: true,
            unavailableMessage: "Unable to retrieve the module's catalogue.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<CatalogueEntryResponse>> SaveCatalogueEntryAsync(string moduleKey, Guid id, SaveCatalogueEntryRequest request, CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<CatalogueEntryResponse>(
            HttpMethod.Put,
            $"{BasePath}/{Uri.EscapeDataString(moduleKey)}/catalogue/{id}",
            request: request,
            requiresAuthentication: true,
            unavailableMessage: "Unable to save the entry.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<CatalogueEntryResponse>> CreateRoleTemplateAsync(string moduleKey, CreateRoleTemplateRequest request, CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<CatalogueEntryResponse>(
            HttpMethod.Post,
            $"{BasePath}/{Uri.EscapeDataString(moduleKey)}/role-templates",
            request: request,
            requiresAuthentication: true,
            unavailableMessage: "Unable to add the role template.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<List<ModuleFlagResponse>>> GetFlagsAsync(string moduleKey, CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<List<ModuleFlagResponse>>(
            HttpMethod.Get,
            $"{BasePath}/{Uri.EscapeDataString(moduleKey)}/flags",
            requiresAuthentication: true,
            unavailableMessage: "Unable to retrieve the module's flags.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppResponse<bool>> SaveFlagAsync(string moduleKey, SaveModuleFlagRequest request, CancellationToken cancellationToken = default)
    {
        return await client.SendAsync<bool>(
            HttpMethod.Put,
            $"{BasePath}/{Uri.EscapeDataString(moduleKey)}/flags",
            request: request,
            requiresAuthentication: true,
            unavailableMessage: "Unable to save the flag.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
