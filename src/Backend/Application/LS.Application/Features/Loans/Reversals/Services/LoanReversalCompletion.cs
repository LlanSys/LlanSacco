using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Loans.Guarantors;
using LS.Application.Features.Loans.LoanProducts;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.SharedKernel.Features.Banking.GuarantorReservations.Events;

namespace LS.Application.Features.Loans.Reversals.Services;

/// <summary>Carries out an approved reversal. The balances and the request for the offsetting journal commit together.</summary>
internal sealed class LoanReversalCompletion(ILoansUnitOfWork unitOfWork, IContextEventPublisher<ILoansUnitOfWork> publisher)
{
    /// <summary>
    /// Approves <paramref name="reversal"/> and carries it out, or locks the loan and asks Banking to change the guarantors'
    /// savings first.
    /// </summary>
    /// <returns>False when it waits for Banking.</returns>
    public async Task<bool> ApproveAsync(
        LoanReversal reversal, LoanReversalPlan plan, string actor, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var loan = plan.Loan;
        reversal.Approve(actor, now);

        if (plan.BankingOperation is not { } operation)
        {
            await CompleteAsync(reversal, loan, 0, now, cancellationToken).ConfigureAwait(false);
            await unitOfWork.LoanApplicationRepository.UpdateAsync(loan, cancellationToken).ConfigureAwait(false);
            return true;
        }

        loan.PendingReversalId = reversal.Id;
        loan.UpdatedAt = now;
        loan.UpdatedBy = actor;
        await unitOfWork.LoanApplicationRepository.UpdateAsync(loan, cancellationToken).ConfigureAwait(false);
        await unitOfWork.LoanReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);

        var isRecovery = reversal.Kind == LoanTransactionKind.GuarantorRecovery;
        await publisher.PublishAsync(
            new GuarantorReservationInstruction(
                loan.TenantId,
                reversal.Id,
                loan.Id,
                operation,
                [.. plan.Pledges.Select(pledge => GuarantorReservationMapping.ToItem(pledge))],
                reversal.RequestedBy,
                RequiredCoverage: isRecovery ? reversal.Amount : 0,
                ApprovedBy: actor,
                EvidenceReference: reversal.JournalReference)
            {
                ReversesOperationId = isRecovery ? reversal.TransactionId : null
            },
            cancellationToken)
            .ConfigureAwait(false);

        return false;
    }

    /// <summary>Changes <paramref name="loan"/>, which the caller saves.</summary>
    /// <param name="guaranteeShortfall">What Banking could not hold again.</param>
    public async Task CompleteAsync(
        LoanReversal reversal, LoanApplication loan, decimal guaranteeShortfall, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (reversal.Kind == LoanTransactionKind.Disbursement)
        {
            await CancelDisbursementAsync(loan, now, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await CancelRepaymentAsync(reversal, loan, now, cancellationToken).ConfigureAwait(false);
        }

        loan.PendingReversalId = null;
        loan.UpdatedAt = now;
        loan.UpdatedBy = reversal.DecidedBy;
        reversal.Complete(now, guaranteeShortfall);
        await unitOfWork.LoanReversalRepository.UpdateAsync(reversal, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(
            JournalPostingRequestedIntegrationEvent.Reversal(
                loan.TenantId,
                reversal.Id,
                reversal.JournalReference,
                $"Reversal of {reversal.JournalReference}: {reversal.Reason}",
                LoanLedgerSubjects.ModuleKey,
                now),
            cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>The loan is approved again and can be paid out once more, with a new schedule.</summary>
    private async Task CancelDisbursementAsync(LoanApplication loan, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var instalments = await unitOfWork.LoanRepaymentScheduleRepository
            .ListAsync(q => q.Where(s => s.LoanApplicationId == loan.Id && s.CancelledAt == null), cancellationToken)
            .ConfigureAwait(false);

        foreach (var instalment in instalments)
        {
            // Money that was never lent earned nothing.
            if (instalment.InterestCharged > 0)
            {
                var reference = LoanJournals.InterestReference(loan, instalment);
                loan.OutstandingInterest -= instalment.InterestCharged;
                await publisher.PublishAsync(
                    JournalPostingRequestedIntegrationEvent.Reversal(
                        loan.TenantId, instalment.Id, reference, $"Reversal of {reference}: the loan was not paid out", LoanLedgerSubjects.ModuleKey, now),
                    cancellationToken)
                    .ConfigureAwait(false);
            }

            instalment.CancelledAt = now;
            await unitOfWork.LoanRepaymentScheduleRepository.UpdateAsync(instalment, cancellationToken).ConfigureAwait(false);
        }

        loan.Status = LoanStatus.Approved;
        loan.StatusBeforeClosing = null;
        loan.DisbursementDate = null;
        loan.DisbursementOperationId = null;
        loan.DisbursementRequestedBy = null;
        loan.ReversedDisbursements++;
    }

    /// <summary>
    /// The exact amounts go back on the loan and on the instalments they paid. Interest already charged and later repayments
    /// keep their amounts.
    /// </summary>
    private async Task CancelRepaymentAsync(LoanReversal reversal, LoanApplication loan, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var repayment = await unitOfWork.LoanRepaymentRepository.FindByIdAsync(reversal.TransactionId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The reversed repayment was not found.");

        repayment.ReversedAt = now;
        loan.OutstandingPrincipal += repayment.PrincipalComponent;
        loan.OutstandingInterest += repayment.InterestComponent;
        await unitOfWork.LoanRepaymentRepository.UpdateAsync(repayment, cancellationToken).ConfigureAwait(false);
        await OpenInstalmentsAsync(repayment, now, reversal.DecidedBy, cancellationToken).ConfigureAwait(false);

        if (loan.Status == LoanStatus.Closed)
        {
            loan.Status = loan.StatusBeforeClosing ?? await FindStatusBeforeClosingAsync(loan, cancellationToken).ConfigureAwait(false);
            loan.StatusBeforeClosing = null;
        }

        if (reversal.Kind == LoanTransactionKind.GuarantorRecovery)
        {
            var recovery = await unitOfWork.GuarantorRecoveryRepository.FindByIdAsync(repayment.Id, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("The reversed recovery was not found.");

            recovery.Status = "Reversed";
            recovery.UpdatedAt = now;
            recovery.UpdatedBy = reversal.DecidedBy;
            await unitOfWork.GuarantorRecoveryRepository.UpdateAsync(recovery, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task OpenInstalmentsAsync(LoanRepayment repayment, DateTimeOffset now, string? actor, CancellationToken cancellationToken)
    {
        var allocations = await unitOfWork.LoanRepaymentAllocationRepository
            .ListAsync(q => q.Where(a => a.LoanRepaymentId == repayment.Id), cancellationToken)
            .ConfigureAwait(false);

        var ids = allocations.Select(allocation => allocation.LoanRepaymentScheduleId).Distinct().ToArray();
        var instalments = ids.Length == 0
            ? []
            : await unitOfWork.LoanRepaymentScheduleRepository.ListAsync(q => q.Where(s => ids.Contains(s.Id)), cancellationToken).ConfigureAwait(false);

        foreach (var instalment in instalments)
        {
            foreach (var allocation in allocations.Where(allocation => allocation.LoanRepaymentScheduleId == instalment.Id))
            {
                instalment.InterestPaid -= allocation.Interest;
                instalment.PrincipalPaid -= allocation.Principal;
            }

            instalment.UpdatedAt = now;
            instalment.UpdatedBy = actor;
            await unitOfWork.LoanRepaymentScheduleRepository.UpdateAsync(instalment, cancellationToken).ConfigureAwait(false);
        }
    }

    // For loans closed before the status was kept. Only a defaulted loan has recoveries, and only cutover loans start active.
    private async Task<LoanStatus> FindStatusBeforeClosingAsync(LoanApplication loan, CancellationToken cancellationToken)
    {
        if (await unitOfWork.GuarantorRecoveryRepository
            .AnyAsync(r => r.LoanId == loan.Id && (r.Status == "Completed" || r.Status == "Reversed"), cancellationToken)
            .ConfigureAwait(false))
        {
            return LoanStatus.Defaulted;
        }

        return loan.OpeningBalanceCutoff is null ? LoanStatus.Disbursed : LoanStatus.Active;
    }
}
