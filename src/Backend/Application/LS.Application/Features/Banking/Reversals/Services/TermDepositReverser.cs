using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Banking.Deposits;
using LS.Application.Features.Banking.Reversals.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Banking.Reversals.Services;

/// <summary>
/// Takes back the latest transaction on a fixed or recurring deposit, and leaves the interest as if it had never happened.
/// Only the latest, because every later transaction was worked out from the balance and interest it left behind.
/// </summary>
internal sealed class TermDepositReverser(IBankingUnitOfWork unitOfWork, IContextEventPublisher<IBankingUnitOfWork> publisher)
    : ITransactionReverser
{
    public bool Reverses(BankingTransactionKind kind) => kind is BankingTransactionKind.TermDeposit or BankingTransactionKind.TermDepositWithdrawal;

    public async Task<ReversalPlan?> PlanAsync(ReversalStep step, CancellationToken cancellationToken)
    {
        var type = step.Kind == BankingTransactionKind.TermDeposit ? DepositTransactionType.Deposit : DepositTransactionType.Withdrawal;
        var original = await unitOfWork.DepositTransactionRepository
            .FirstOrDefaultAsync(t => t.Id == step.TransactionId && t.Type == type, cancellationToken)
            .ConfigureAwait(false);

        if (original is null)
        {
            return null;
        }

        var account = await unitOfWork.DepositAccountRepository
            .FirstOrDefaultAsync(a => a.Id == original.DepositAccountId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The deposit transaction has no account.");

        // What still stands on the account, apart from this transaction and the penalty charged with it.
        var others = await unitOfWork.DepositTransactionRepository.ListAsync(
            q => q.Where(t => t.DepositAccountId == account.Id && t.Id != original.Id && t.ParentTransactionId != original.Id
                && t.ReversedAt == null && t.ReversalOfId == null)
                .Select(t => new { t.Type, t.CreatedAt }),
            cancellationToken)
            .ConfigureAwait(false);

        var later = others.Where(t => t.CreatedAt > original.CreatedAt).Select(t => t.Type).ToArray();

        return new ReversalPlan
        {
            Transaction = original,
            JournalReference = DepositJournals.Reference(original),
            PaymentReference = original.Reference,
            MemberId = account.MemberId,
            Amount = original.Amount,
            RecordedAt = original.CreatedAt,
            PostedBy = original.CreatedBy,
            Problem = FindProblem(account, original, later),
            ApplyAsync = (note, actor, token) => ApplyAsync(step, original, account, others.Count == 0, actor, token)
        };
    }

    private static AppError? FindProblem(DepositAccount account, DepositTransaction original, IReadOnlyCollection<DepositTransactionType> later)
    {
        if (later.Contains(DepositTransactionType.InterestAccrual))
        {
            return AppError.BusinessRule("The deposit has matured and its interest has been paid, so this transaction can no longer be reversed.");
        }

        if (later.Count > 0)
        {
            return AppError.BusinessRule("Only the latest transaction on the deposit can be reversed. Reverse the later ones first.");
        }

        return original.Type == DepositTransactionType.Deposit && account.Balance < original.Amount
            ? AppError.BusinessRule("The deposit no longer holds this money.")
            : null;
    }

    private async Task ApplyAsync(
        ReversalStep step,
        DepositTransaction original,
        DepositAccount account,
        bool leavesNothing,
        string actor,
        CancellationToken cancellationToken)
    {
        var product = await unitOfWork.DepositProductRepository
            .FirstOrDefaultAsync(p => p.Id == account.DepositProductId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The deposit has no product.");

        account.AccrueInterest(product.InterestRate, DateOnly.FromDateTime(step.Now.UtcDateTime).AddDays(-1));
        var firstDay = DateOnly.FromDateTime(original.CreatedAt.UtcDateTime);

        if (original.Type == DepositTransactionType.Deposit)
        {
            account.Balance -= original.Amount;
            account.AccruedInterest = leavesNothing
                ? 0
                : Math.Max(0, account.AccruedInterest - account.InterestOn(original.Amount, product.InterestRate, firstDay));

            await SaveAsync(original, DepositTransaction.Reverse(original, account.Balance, actor), step.Now, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var penalties = await unitOfWork.DepositTransactionRepository
                .ListAsync(q => q.Where(t => t.ParentTransactionId == original.Id && t.Type == DepositTransactionType.Penalty), cancellationToken)
                .ConfigureAwait(false);

            account.Balance += original.Amount;
            var reversal = DepositTransaction.Reverse(original, account.Balance, actor);
            await SaveAsync(original, reversal, step.Now, cancellationToken).ConfigureAwait(false);

            foreach (var penalty in penalties)
            {
                account.Balance += penalty.Amount;
                await SaveAsync(penalty, DepositTransaction.Reverse(penalty, account.Balance, actor, reversal.Id), step.Now, cancellationToken)
                    .ConfigureAwait(false);
            }

            account.AccruedInterest += penalties.Sum(p => p.InterestForfeited ?? 0)
                + account.InterestOn(original.Amount + penalties.Sum(p => p.Amount), product.InterestRate, firstDay);
        }

        var change = account.TakeUnpostedInterest();
        await unitOfWork.DepositAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);

        if (change != 0)
        {
            await publisher.PublishAsync(
                DepositJournals.InterestChanged(step.TenantId, product.Id, change, step.Now, "Deposit interest corrected by a reversal"),
                cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task SaveAsync(DepositTransaction original, DepositTransaction reversal, DateTimeOffset now, CancellationToken cancellationToken)
    {
        original.ReversedAt = now;
        await unitOfWork.DepositTransactionRepository.UpdateAsync(original, cancellationToken).ConfigureAwait(false);
        await unitOfWork.DepositTransactionRepository.CreateAsync(reversal, cancellationToken).ConfigureAwait(false);
    }
}
