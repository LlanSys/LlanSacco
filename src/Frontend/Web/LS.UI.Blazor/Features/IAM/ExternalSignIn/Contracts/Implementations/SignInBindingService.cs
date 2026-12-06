using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.UI.Blazor.Features.IAM.ExternalSignIn.Contracts.Interfaces;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;

namespace LS.UI.Blazor.Features.IAM.ExternalSignIn.Contracts.Implementations;

/// <summary>Typed client for the sign-in directory API. Ported from StarterTemplate.</summary>
internal sealed class SignInBindingService(IBackendApiClient client) : ISignInBindingService
{
    private const string BindingsPath = "api/v1/iam/sign-in/bindings";
    private const string Unavailable = "The sign-in directory service is unavailable. Please try again.";

    public Task<AppResponse<SignInBindingsResponse>> GetBindingsAsync(CancellationToken cancellationToken = default)
    {
        return client.SendAsync<SignInBindingsResponse>(
            HttpMethod.Get,
            BindingsPath,
            unavailableMessage: Unavailable,
            cancellationToken: cancellationToken);
    }

    public Task<AppResponse<IReadOnlyList<SsoProviderResponse>>> GetProvidersAsync(CancellationToken cancellationToken = default)
    {
        return client.SendAsync<IReadOnlyList<SsoProviderResponse>>(
            HttpMethod.Get,
            "api/v1/iam/auth/sso/providers",
            requiresAuthentication: false,
            unavailableMessage: Unavailable,
            cancellationToken: cancellationToken);
    }

    public Task<AppResponse<SignInBindingLinkResponse>> CreateLinkAsync(string provider, CancellationToken cancellationToken = default)
    {
        return client.SendAsync<SignInBindingLinkResponse>(
            HttpMethod.Post,
            $"{BindingsPath}/requests",
            new CreateSignInBindingRequest(provider),
            unavailableMessage: Unavailable,
            cancellationToken: cancellationToken);
    }

    public Task<AppResponse<bool>> RevokeLinkAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        return client.SendAsync<bool>(
            HttpMethod.Delete,
            $"{BindingsPath}/requests/{requestId:D}",
            unavailableMessage: Unavailable,
            cancellationToken: cancellationToken);
    }

    public Task<AppResponse<bool>> RemoveAsync(Guid bindingId, CancellationToken cancellationToken = default)
    {
        return client.SendAsync<bool>(
            HttpMethod.Delete,
            $"{BindingsPath}/{bindingId:D}",
            unavailableMessage: Unavailable,
            cancellationToken: cancellationToken);
    }

    public Task<AppResponse<SignInBindingsResponse>> GetWorkspaceBindingsAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        return client.SendAsync<SignInBindingsResponse>(
            HttpMethod.Get,
            PlatformPath(tenantId),
            unavailableMessage: Unavailable,
            cancellationToken: cancellationToken);
    }

    public Task<AppResponse<bool>> ReleaseAsync(Guid tenantId, Guid bindingId, string reason, CancellationToken cancellationToken = default)
    {
        return client.SendAsync<bool>(
            HttpMethod.Post,
            $"{PlatformPath(tenantId)}/{bindingId:D}/release",
            new ReleaseSignInBindingRequest(reason),
            unavailableMessage: Unavailable,
            cancellationToken: cancellationToken);
    }

    private static string PlatformPath(Guid tenantId) => $"api/v1/control-plane/tenants/{tenantId:D}/sign-in-bindings";
}
