using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Shares.Entities;

namespace LS.Application.Features.Banking.Contracts.Implementations;

internal sealed class CheckoffDepositTargets(IBankingUnitOfWork unitOfWork) : ICheckoffDepositTargets
{
    public async Task<CheckoffDepositCheck> CheckAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var savings = await unitOfWork.SavingsProductRepository.CountAsync(
            p => p.TenantId == tenantId && p.IsActive && p.IsDefaultCheckoffTarget, cancellationToken)
            .ConfigureAwait(false);

        var shares = await FindShareProductAsync(tenantId, cancellationToken).ConfigureAwait(false);

        return new CheckoffDepositCheck(
            savings == 1 ? null : "Choose one savings product for checkoff under Banking, Savings Products.",
            shares is not null ? null : "Choose one share product for checkoff under Banking, Share Products.",
            shares?.PricePerShare ?? 0);
    }

    public async Task<Guid> ResolveSavingsProductAsync(Guid tenantId, string reference, CancellationToken cancellationToken)
    {
        var prior = await unitOfWork.SavingsTransactionRepository.FirstOrDefaultAsync(
            t => t.TenantId == tenantId && t.ExternalReferenceId == reference, cancellationToken)
            .ConfigureAwait(false);

        if (prior is not null)
        {
            var account = await unitOfWork.SavingsAccountRepository.FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.Id == prior.SavingsAccountId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException("Original savings account was not found.");

            return account.SavingsProductId;
        }

        var products = await unitOfWork.SavingsProductRepository.ListAsync(
            q => q
                .Where(p => p.TenantId == tenantId && p.IsActive && p.IsDefaultCheckoffTarget)
                .Take(2),
            cancellationToken)
            .ConfigureAwait(false);

        if (products.Count != 1)
        {
            throw new InvalidOperationException("Exactly one active checkoff savings product is required.");
        }

        return products.Single().Id;
    }

    public async Task<Guid> ResolveShareProductAsync(Guid tenantId, string reference, CancellationToken cancellationToken)
    {
        var prior = await unitOfWork.ShareTransactionRepository.FirstOrDefaultAsync(
            t => t.TenantId == tenantId && t.ReferenceNumber == reference, cancellationToken)
            .ConfigureAwait(false);

        if (prior is not null)
        {
            var account = await unitOfWork.ShareAccountRepository.FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.Id == prior.ShareAccountId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException("Original share account was not found.");

            return account.ShareProductId;
        }

        var product = await FindShareProductAsync(tenantId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Exactly one active checkoff share product is required.");

        return product.Id;
    }

    /// <summary>The product chosen for checkoff, or the only one there is.</summary>
    private async Task<ShareProduct?> FindShareProductAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var products = await unitOfWork.ShareProductRepository.ListAsync(
            q => q.Where(p => p.TenantId == tenantId && p.IsActive)
                .OrderByDescending(p => p.IsDefaultCheckoffTarget)
                .Take(2),
            cancellationToken)
            .ConfigureAwait(false);

        return products switch
        {
            [var only] => only,
            [{ IsDefaultCheckoffTarget: true } chosen, { IsDefaultCheckoffTarget: false }] => chosen,
            _ => null
        };
    }
}
