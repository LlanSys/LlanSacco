using System.Security.Cryptography;
using System.Text;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;

/// <summary>
/// Decides from stored records which accounts may use passkeys, and whether a passkey is new or belongs to an account.
/// </summary>
internal sealed class PasskeyCredentialPolicy(IIamUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider)
{
    internal bool CanUseAccount(AppUser user)
    {
        return user.IsActive
            && !user.IsDeleted
            && user.EmailConfirmed
            && user.TenantId != Guid.Empty
            && user.TenantId == tenantProvider.TenantId;
    }

    /// <summary>No account in any workspace has registered the passkey, including one that was later removed.</summary>
    internal async Task<bool> IsUniqueAsync(AppUser user, byte[] credentialId, CancellationToken cancellationToken)
    {
        if (!CanUseAccount(user) || credentialId.Length == 0)
        {
            return false;
        }

        return !await unitOfWork.Fido2CredentialRepository
            .FindByCondition(credential => credential.CredentialId == credentialId)
            .IgnoreQueryFilters()
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    internal async Task<bool> IsOwnerAsync(
        AppUser user,
        byte[] credentialId,
        byte[]? userHandle,
        CancellationToken cancellationToken)
    {
        if (!CanUseAccount(user)
            || credentialId.Length == 0
            || userHandle is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(user.Id), userHandle))
        {
            return false;
        }

        return await unitOfWork.Fido2CredentialRepository
            .AnyAsync(
                credential => credential.UserId == user.Id
                    && credential.TenantId == user.TenantId
                    && !credential.IsDeleted
                    && credential.CredentialId == credentialId
                    && credential.UserHandle == userHandle,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
