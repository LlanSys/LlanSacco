using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;

namespace LS.Application.Features.IAM.Users.Contracts.Interfaces;

/// <summary>
/// Connects Microsoft or Google to an existing account. The signed-in user confirms their password and receives a
/// single-use connection ticket; the provider callback redeems it and links the external login. This is how existing
/// users get a provider link, since nothing links accounts by email.
/// </summary>
public interface IExternalIdentityConnection
{
    Task<AppResponse<string>> StartAsync(ConnectExternalIdentityRequest request, CancellationToken cancellationToken);

    Task<AppResponse<bool>> ConnectAsync(string ticket, string provider, string providerKey, CancellationToken cancellationToken);
}
