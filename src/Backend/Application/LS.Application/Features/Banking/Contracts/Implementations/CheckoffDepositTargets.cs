using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;

namespace LS.Application.Features.Banking.Contracts.Implementations;

internal sealed class CheckoffDepositTargets(IBankingUnitOfWork unitOfWork) : ICheckoffDepositTargets
{
    public async Task<Guid> ResolveSavingsProductAsync(Guid tenantId, string reference, CancellationToken cancellationToken)
    {
        var prior = await unitOfWork.SavingsTransactionRepository.FirstOrDefaultAsync(
            t => t.TenantId == tenantId && t.ExternalReferenceId == reference, cancellationToken).ConfigureAwait(false);

        if (prior is not null)
        {
            var account = await unitOfWork.SavingsAccountRepository.FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.Id == prior.SavingsAccountId, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Original savings account was not found.");

            return account.SavingsProductId;
        }

        var products = await unitOfWork.SavingsProductRepository.ListAsync(
            q => q
                .Where(p => p.TenantId == tenantId && p.IsActive && p.IsDefaultCheckoffTarget)
                .Take(2),
            cancellationToken).ConfigureAwait(false);

        if (products.Count != 1)
        {
            throw new InvalidOperationException("Exactly one active checkoff savings product is required.");
        }

        return products.Single().Id;
    }

    public async Task<Guid> ResolveShareProductAsync(Guid tenantId, string reference, CancellationToken cancellationToken)
    {
        var prior = await unitOfWork.ShareTransactionRepository.FirstOrDefaultAsync(
            t => t.TenantId == tenantId && t.ReferenceNumber == reference, cancellationToken).ConfigureAwait(false);

        if (prior is not null)
        {
            var account = await unitOfWork.ShareAccountRepository.FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.Id == prior.ShareAccountId, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Original share account was not found.");

            return account.ShareProductId;
        }

        var products = await unitOfWork.ShareProductRepository.ListAsync(
            q => q
                .Where(p => p.TenantId == tenantId && p.IsActive)
                .Take(2),
            cancellationToken).ConfigureAwait(false);

        if (products.Count != 1)
        {
            throw new InvalidOperationException("Exactly one active checkoff share product is required.");
        }

        return products.Single().Id;
    }
}
