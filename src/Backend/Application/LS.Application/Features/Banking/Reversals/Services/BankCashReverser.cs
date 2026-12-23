using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.FOSA;
using LS.Application.Features.Banking.Reversals.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;

namespace LS.Application.Features.Banking.Reversals.Services;

/// <summary>Takes back cash recorded as moved between the bank and a vault.</summary>
internal sealed class BankCashReverser(IBankingUnitOfWork unitOfWork) : ITransactionReverser
{
    public bool Reverses(BankingTransactionKind kind) => kind is BankingTransactionKind.BankToVault or BankingTransactionKind.VaultToBank;

    public async Task<ReversalPlan?> PlanAsync(ReversalStep step, CancellationToken cancellationToken)
    {
        var type = step.Kind == BankingTransactionKind.BankToVault ? CashMovementType.BankToVault : CashMovementType.VaultToBank;
        var original = await unitOfWork.CashMovementRepository
            .FirstOrDefaultAsync(m => m.Id == step.TransactionId && m.Type == type, cancellationToken)
            .ConfigureAwait(false);

        if (original is null)
        {
            return null;
        }

        var vault = await unitOfWork.VaultRepository
            .FirstOrDefaultAsync(v => v.Id == original.VaultId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The cash movement has no vault.");

        return new ReversalPlan
        {
            Transaction = original,
            JournalReference = FosaJournals.Reference(original),
            Amount = original.Amount,
            RecordedAt = original.CreatedAt,
            PostedBy = original.CreatedBy,
            Problem = type == CashMovementType.BankToVault && vault.CurrentBalance < original.Amount
                ? AppError.BusinessRule($"{vault.Name} holds only {vault.CurrentBalance.ToKes()}.")
                : null,
            ApplyAsync = (_, actor, token) => ApplyAsync(original, vault, step.Now, actor, token)
        };
    }

    private async Task ApplyAsync(CashMovement original, Vault vault, DateTimeOffset now, string actor, CancellationToken cancellationToken)
    {
        var collected = original.Type == CashMovementType.BankToVault;
        vault.CurrentBalance += collected ? -original.Amount : original.Amount;
        original.ReversedAt = now;

        await unitOfWork.VaultRepository.UpdateAsync(vault, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CashMovementRepository.UpdateAsync(original, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CashMovementRepository.CreateAsync(
            new CashMovement
            {
                TenantId = original.TenantId,
                Type = collected ? CashMovementType.BankToVaultReversal : CashMovementType.VaultToBankReversal,
                VaultId = original.VaultId,
                Amount = original.Amount,
                Reference = JournalPostingRequestedIntegrationEvent.ReversalReference(FosaJournals.Reference(original)),
                ReversalOfId = original.Id,
                CreatedBy = actor
            },
            cancellationToken)
            .ConfigureAwait(false);
    }
}
