using LS.Application.Features.Banking.Reversals.Services;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.GuarantorReservations.Entities;
using LS.Domain.Features.Banking.GuarantorReservations.Enums;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.SharedKernel.Features.Banking.GuarantorReservations.Events;

namespace LS.Application.Features.Banking.GuarantorReservations.Services;

/// <summary>
/// Undoes what a reversed loan transaction did to its guarantors. Everything is checked before anything changes, so a
/// refusal leaves the savings and holds as they were.
/// </summary>
internal sealed class GuaranteeRestorer(IBankingUnitOfWork unitOfWork, InterestDates dates)
{
    /// <summary>Why it cannot be done, or null; and how much could not be held again.</summary>
    public async Task<(string? Problem, decimal Shortfall)> RestoreAsync(
        GuarantorReservationInstruction instruction,
        GuarantorReservationOperation operation,
        IReadOnlyDictionary<Guid, GuarantorReservation> reservations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var isUncommit = operation == GuarantorReservationOperation.Uncommit;

        foreach (var item in instruction.Items)
        {
            if (!reservations.TryGetValue(item.PledgeId, out var reservation)
                || !(isUncommit ? reservation.State == GuarantorReservationState.Committed : reservation.CanReinstate))
            {
                return ("Banking's guarantees for this loan do not match. Ask Banking to reconcile them first.", 0);
            }
        }

        var pledgeIds = instruction.Items.Select(item => item.PledgeId).ToArray();
        var recoveryId = operation == GuarantorReservationOperation.ReverseRecovery ? instruction.ReversesOperationId : null;
        var recoveries = isUncommit
            ? []
            : await unitOfWork.SavingsTransactionRepository
                .ListAsync(
                    q => q.Where(t => t.Type == SavingsTransactionType.GuarantorRecovery && t.ReversedAt == null
                        && ((recoveryId != null && t.GuarantorOperationId == recoveryId) || pledgeIds.Contains(t.GuarantorPledgeId!.Value))),
                    cancellationToken)
                .ConfigureAwait(false);

        var returned = recoveryId is null ? [] : recoveries.Where(t => t.GuarantorOperationId == recoveryId).ToList();

        if (recoveryId is not null && returned.Sum(t => t.Amount) != instruction.RequiredCoverage)
        {
            return ("Banking has no recovery of this amount left to return.", 0);
        }

        var accountIds = instruction.Items.Select(item => item.SavingsAccountId)
            .Concat(returned.Select(t => t.SavingsAccountId))
            .Distinct()
            .ToArray();

        var accounts = (await unitOfWork.SavingsAccountRepository
            .ListAsync(q => q.Where(a => accountIds.Contains(a.Id)), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(a => a.Id);

        if (accounts.Count != accountIds.Length)
        {
            return ("A guarantor's savings account no longer exists.", 0);
        }

        var actor = instruction.ApprovedBy!;

        foreach (var transaction in returned)
        {
            await ReturnAsync(transaction, accounts[transaction.SavingsAccountId], instruction.OperationId, actor, now, cancellationToken)
                .ConfigureAwait(false);
        }

        var shortfall = 0m;

        if (isUncommit)
        {
            foreach (var reservation in reservations.Values)
            {
                accounts[reservation.SavingsAccountId].LockedFunds -= reservation.Uncommit(now);
            }
        }
        else
        {
            var taken = recoveries.Except(returned)
                .GroupBy(t => t.GuarantorPledgeId!.Value)
                .ToDictionary(pledge => pledge.Key, pledge => pledge.Sum(t => t.Amount));

            shortfall = await HoldAgainAsync(reservations, accounts, taken, cancellationToken).ConfigureAwait(false);
        }

        foreach (var reservation in reservations.Values)
        {
            reservation.UpdatedBy = actor;
            reservation.UpdatedAt = now;
            await unitOfWork.GuarantorReservationRepository.UpdateAsync(reservation, cancellationToken).ConfigureAwait(false);
        }

        foreach (var account in accounts.Values.OrderBy(a => a.Id))
        {
            await unitOfWork.SavingsAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        }

        return (null, shortfall);
    }

    /// <summary>Gives one guarantor their savings back. An account closed since opens again, because it holds money again.</summary>
    private async Task ReturnAsync(
        SavingsTransaction transaction,
        SavingsAccount account,
        Guid operationId,
        string actor,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var effectiveAt = await dates
            .ForSavingsAsync(account.SavingsProductId, transaction.EffectiveAt ?? transaction.CreatedAt, now, cancellationToken)
            .ConfigureAwait(false);

        var reversal = SavingsTransaction.Reverse(transaction, effectiveAt, "Guarantor recovery reversed", actor);
        reversal.GuarantorOperationId = operationId;
        reversal.GuarantorPledgeId = transaction.GuarantorPledgeId;
        reversal.CreatedAt = now;
        transaction.ReversedAt = now;
        account.Balance += transaction.Amount;
        account.IsActive = true;
        await unitOfWork.SavingsTransactionRepository.UpdateAsync(transaction, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SavingsTransactionRepository.CreateAsync(reversal, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Brings every hold back to the pledge less what recoveries still take from it. The member owes the money whether or not
    /// the guarantors still have it, so a hold takes what is available and the rest is reported.
    /// </summary>
    private async Task<decimal> HoldAgainAsync(
        IReadOnlyDictionary<Guid, GuarantorReservation> reservations,
        Dictionary<Guid, SavingsAccount> accounts,
        Dictionary<Guid, decimal> taken,
        CancellationToken cancellationToken)
    {
        var productIds = accounts.Values.Select(a => a.SavingsProductId).Distinct().ToArray();
        var minimums = (await unitOfWork.SavingsProductRepository
            .ListAsync(q => q.Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.MinimumBalance }), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(p => p.Id, p => p.MinimumBalance);

        var shortfall = 0m;

        foreach (var reservation in reservations.Values.OrderBy(r => r.PledgeId))
        {
            var account = accounts[reservation.SavingsAccountId];
            var missing = reservation.Amount - taken.GetValueOrDefault(reservation.PledgeId) - reservation.RemainingAmount;
            var available = account.IsActive ? account.GetAvailableBalance(minimums[account.SavingsProductId]) : 0;

            // Pledges are whole cents, savings may not be.
            var held = Math.Round(Math.Clamp(available, 0, missing), 2, MidpointRounding.ToZero);
            reservation.Reinstate(held);
            account.LockedFunds += held;
            shortfall += missing - held;
        }

        return shortfall;
    }
}
