using LS.Application.Features.Banking.Reversals.Contracts.Interfaces;
using LS.Application.Features.Banking.Savings;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;

namespace LS.Application.Features.Banking.Reversals.Services;

/// <summary>
/// Takes back a savings deposit while the member still has the money, or returns a withdrawal with its fee. An account the
/// withdrawal closed opens again, because it holds money again.
/// </summary>
internal sealed class SavingsReverser(IBankingUnitOfWork unitOfWork, InterestDates dates) : ITransactionReverser
{
    public bool Reverses(BankingTransactionKind kind) => kind is BankingTransactionKind.SavingsDeposit or BankingTransactionKind.SavingsWithdrawal;

    public async Task<ReversalPlan?> PlanAsync(ReversalStep step, CancellationToken cancellationToken)
    {
        var type = step.Kind == BankingTransactionKind.SavingsDeposit ? SavingsTransactionType.Deposit : SavingsTransactionType.Withdrawal;
        var original = await unitOfWork.SavingsTransactionRepository
            .FirstOrDefaultAsync(t => t.Id == step.TransactionId && t.Type == type, cancellationToken)
            .ConfigureAwait(false);

        if (original is null)
        {
            return null;
        }

        var account = await unitOfWork.SavingsAccountRepository
            .FirstOrDefaultAsync(a => a.Id == original.SavingsAccountId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The savings transaction has no account.");

        return new ReversalPlan
        {
            Transaction = original,
            JournalReference = SavingsJournals.Reference(original),
            PaymentReference = original.ExternalReferenceId,
            MemberId = account.MemberId,
            Amount = original.Amount,
            RecordedAt = original.CreatedAt,
            PostedBy = original.CreatedBy,
            Problem = type == SavingsTransactionType.Deposit ? FindProblem(account, original) : null,
            ApplyAsync = (note, actor, token) => ApplyAsync(original, account, step.Now, note, actor, token)
        };
    }

    internal static AppError? FindProblem(SavingsAccount account, SavingsTransaction deposit)
    {
        var left = account.Balance - deposit.Amount;

        if (left < 0)
        {
            return AppError.BusinessRule(
                $"The member has already used part of this money: the account holds {account.Balance.ToKes()}. Recover it first.");
        }

        return left < account.LockedFunds
            ? AppError.BusinessRule($"{account.LockedFunds.ToKes()} of the account guarantees loans. Release the guarantees first.")
            : null;
    }

    private async Task ApplyAsync(
        SavingsTransaction original, SavingsAccount account, DateTimeOffset now, string note, string actor, CancellationToken cancellationToken)
    {
        var effectiveAt = await dates
            .ForSavingsAsync(account.SavingsProductId, original.EffectiveAt ?? original.CreatedAt, now, cancellationToken)
            .ConfigureAwait(false);

        var reversal = SavingsTransaction.Reverse(original, effectiveAt, note, actor);
        await SaveAsync(original, reversal, now, cancellationToken).ConfigureAwait(false);

        if (original.Type == SavingsTransactionType.Deposit)
        {
            account.Balance -= original.Amount;
        }
        else
        {
            account.Balance += original.Amount;
            account.IsActive = true;
            var fees = await unitOfWork.SavingsTransactionRepository
                .ListAsync(q => q.Where(t => t.ParentTransactionId == original.Id && t.Type == SavingsTransactionType.Fee), cancellationToken)
                .ConfigureAwait(false);

            foreach (var fee in fees)
            {
                account.Balance += fee.Amount;
                await SaveAsync(fee, SavingsTransaction.Reverse(fee, effectiveAt, note, actor, reversal.Id), now, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        await unitOfWork.SavingsAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
    }

    private async Task SaveAsync(SavingsTransaction original, SavingsTransaction reversal, DateTimeOffset now, CancellationToken cancellationToken)
    {
        original.ReversedAt = now;
        await unitOfWork.SavingsTransactionRepository.UpdateAsync(original, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SavingsTransactionRepository.CreateAsync(reversal, cancellationToken).ConfigureAwait(false);
    }
}
