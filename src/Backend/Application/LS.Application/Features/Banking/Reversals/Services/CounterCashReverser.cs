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

/// <summary>
/// Takes back cash recorded at the counter, through a till that is open now. Counts already made never change; if the cash
/// itself did not move, the till's next count shows the difference.
/// </summary>
internal sealed class CounterCashReverser(IBankingUnitOfWork unitOfWork) : ITransactionReverser
{
    public bool Reverses(BankingTransactionKind kind) => kind is BankingTransactionKind.CounterDeposit or BankingTransactionKind.CounterWithdrawal;

    public async Task<ReversalPlan?> PlanAsync(ReversalStep step, CancellationToken cancellationToken)
    {
        var type = step.Kind == BankingTransactionKind.CounterDeposit ? OtcTransactionType.CashDeposit : OtcTransactionType.CashWithdrawal;
        var original = await unitOfWork.FosaTransactionRepository
            .FirstOrDefaultAsync(t => t.Id == step.TransactionId && t.Type == type, cancellationToken)
            .ConfigureAwait(false);

        if (original is null)
        {
            return null;
        }

        var account = await unitOfWork.FosaAccountRepository
            .FirstOrDefaultAsync(a => a.Id == original.FosaAccountId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The counter transaction has no account.");

        var tillId = step.TellerTillId ?? original.TellerTillId;
        var till = step.IsApproval
            ? await unitOfWork.TellerTillRepository.FirstOrDefaultAsync(t => t.Id == tillId, cancellationToken).ConfigureAwait(false)
            : null;

        return new ReversalPlan
        {
            Transaction = original,
            JournalReference = FosaJournals.Reference(original),
            PaymentReference = original.Reference,
            MemberId = account.MemberId,
            TellerTillId = original.TellerTillId,
            Amount = original.Amount,
            RecordedAt = original.CreatedAt,
            PostedBy = original.CreatedBy,
            Problem = FindProblem(original, account) ?? (step.IsApproval ? FindTillProblem(original, till) : null),
            ApplyAsync = (_, actor, token) => ApplyAsync(original, account, till!, step.Now, actor, token)
        };
    }

    private static AppError? FindProblem(FosaTransaction original, FosaAccount account)
    {
        if (!account.IsActive)
        {
            return AppError.BusinessRule("The member's FOSA account is not active.");
        }

        return original.Type == OtcTransactionType.CashDeposit && account.Balance + account.OverdraftLimit < original.Amount
            ? AppError.BusinessRule(
                $"The member has already used part of this money: the account holds {account.Balance.ToKes()}. Recover it first.")
            : null;
    }

    private static AppError? FindTillProblem(FosaTransaction original, TellerTill? till)
    {
        if (till is null || till.Status != TillStatus.Open)
        {
            return AppError.BusinessRule("Choose a till that is open now for the cash to go through.");
        }

        return original.Type == OtcTransactionType.CashDeposit && till.CurrentBalance < original.Amount
            ? AppError.BusinessRule($"{till.TillName} holds only {till.CurrentBalance.ToKes()}. Give it cash first, or choose another till.")
            : null;
    }

    private async Task ApplyAsync(
        FosaTransaction original, FosaAccount account, TellerTill till, DateTimeOffset now, string actor, CancellationToken cancellationToken)
    {
        var change = original.Type == OtcTransactionType.CashDeposit ? -original.Amount : original.Amount;
        account.Balance += change;
        till.CurrentBalance += change;
        original.ReversedAt = now;

        await unitOfWork.FosaAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        await unitOfWork.TellerTillRepository.UpdateAsync(till, cancellationToken).ConfigureAwait(false);
        await unitOfWork.FosaTransactionRepository.UpdateAsync(original, cancellationToken).ConfigureAwait(false);

        var reference = JournalPostingRequestedIntegrationEvent.ReversalReference(FosaJournals.Reference(original));
        await unitOfWork.FosaTransactionRepository
            .CreateAsync(FosaTransaction.Reverse(original, till.Id, reference, actor), cancellationToken)
            .ConfigureAwait(false);
    }
}
