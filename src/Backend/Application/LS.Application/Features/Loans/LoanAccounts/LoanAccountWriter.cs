using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Loans;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Loans.LoanAccounts;

/// <summary>Charges what has fallen due on a loan, and saves its instalments with the interest journals.</summary>
internal sealed class LoanAccountWriter(
    ILoansUnitOfWork unitOfWork,
    IContextEventPublisher<ILoansUnitOfWork> publisher,
    ILedgerLocks ledgerLocks)
{
    /// <summary>The loan's account with everything due by <paramref name="now"/> charged. Nothing is saved yet.</summary>
    public async Task<LoanAccount> OpenAsync(LoanApplication loan, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var account = await LoanAccountReader.ReadAsync(unitOfWork, loan, cancellationToken).ConfigureAwait(false);
        var today = KenyaTime.DateOf(now);

        if (account.NextDueOn <= today)
        {
            account.ChargeThrough(today, await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false));
        }

        return account;
    }

    /// <summary>
    /// Copies the balances to <paramref name="loan"/>, which the caller saves. A repayment must already be added, because its
    /// allocations refer to it.
    /// </summary>
    public async Task SaveAsync(LoanApplication loan, LoanAccount account, string actor, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var instalment in account.Changed)
        {
            if (account.Added.Contains(instalment))
            {
                instalment.CreatedBy = actor;
                instalment.CreatedAt = now;
                await unitOfWork.LoanRepaymentScheduleRepository.CreateAsync(instalment, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                instalment.UpdatedBy = actor;
                instalment.UpdatedAt = now;
                await unitOfWork.LoanRepaymentScheduleRepository.UpdateAsync(instalment, cancellationToken).ConfigureAwait(false);
            }
        }

        foreach (var allocation in account.NewAllocations)
        {
            allocation.CreatedBy = actor;
            allocation.CreatedAt = now;
            await unitOfWork.LoanRepaymentAllocationRepository.CreateAsync(allocation, cancellationToken).ConfigureAwait(false);
        }

        foreach (var instalment in account.Charged.Where(instalment => instalment.InterestCharged > 0))
        {
            await publisher.PublishAsync(LoanJournals.InterestCharge(loan, instalment), cancellationToken).ConfigureAwait(false);
        }

        loan.OutstandingPrincipal = account.Principal;
        loan.OutstandingInterest = account.Interest;
        loan.UpdatedBy = actor;
        loan.UpdatedAt = now;
    }
}
