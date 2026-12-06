using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using LS.SharedKernel.Features.IAM.Users.Dtos;

namespace LS.UI.Blazor.Features.IAM.ExternalSignIn.Contracts.Interfaces;

/// <summary>Calls the sign-in directory API: the workspace's own bindings, and platform staff view and release.</summary>
public interface ISignInBindingService
{
    Task<AppResponse<SignInBindingsResponse>> GetBindingsAsync(CancellationToken cancellationToken = default);

    Task<AppResponse<IReadOnlyList<SsoProviderResponse>>> GetProvidersAsync(CancellationToken cancellationToken = default);

    Task<AppResponse<SignInBindingLinkResponse>> CreateLinkAsync(string provider, CancellationToken cancellationToken = default);

    Task<AppResponse<bool>> RevokeLinkAsync(Guid requestId, CancellationToken cancellationToken = default);

    Task<AppResponse<bool>> RemoveAsync(Guid bindingId, CancellationToken cancellationToken = default);

    Task<AppResponse<SignInBindingsResponse>> GetWorkspaceBindingsAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<AppResponse<bool>> ReleaseAsync(Guid tenantId, Guid bindingId, string reason, CancellationToken cancellationToken = default);
}
