using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Loans.Collections.Enums;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Loans.Reversals.Services;

/// <summary>
/// Decides whether a loan transaction can be reversed. The same checks run when a reversal is requested and again when it
/// is approved, because the loan changes in between.
/// </summary>
internal sealed class LoanReversalPlanner(ILoansUnitOfWork unitOfWork, IPostedJournals postedJournals)
{
    /// <summary>Banking operations, by the names its instructions use.</summary>
    private const string Uncommit = "Uncommit";
    private const string Reinstate = "Reinstate";
    private const string ReverseRecovery = "ReverseRecovery";

    public static bool IsReversal(string operation) => operation is Uncommit or Reinstate or ReverseRecovery;

    public const string NotInLedger = "This transaction is not in the ledger yet. Try again in a minute, or ask Accounting to post it first.";

    /// <param name="transactionId">The repayment, or the loan for a disbursement.</param>
    /// <param name="isForCheckoff">CheckOff reverses a repayment it made. Nobody else may.</param>
    public async Task<AppResponse<LoanReversalPlan>> PlanAsync(
        LoanTransactionKind kind, Guid transactionId, CancellationToken cancellationToken, bool isForCheckoff = false)
    {
        var planned = kind == LoanTransactionKind.Disbursement
            ? await PlanDisbursementAsync(transactionId, cancellationToken).ConfigureAwait(false)
            : await PlanRepaymentAsync(kind, transactionId, isForCheckoff, cancellationToken).ConfigureAwait(false);

        if (!planned.IsSuccess || planned.Data is not { } plan)
        {
            return planned;
        }

        if (LoanReversalRules.WhyLocked(plan.Loan) is { } locked)
        {
            return AppResponses.Failure<LoanReversalPlan>(locked);
        }

        string[] references = [plan.JournalReference, .. plan.InterestReferences];
        var posted = await postedJournals.FindAsync(references, cancellationToken).ConfigureAwait(false);

        if (!references.All(posted.Contains))
        {
            return Refuse(NotInLedger);
        }

        return plan.BankingOperation is null
            ? planned
            : await FindGuaranteeProblemAsync(plan.Loan, cancellationToken).ConfigureAwait(false) is { } problem ? Refuse(problem) : planned;
    }

    private async Task<AppResponse<LoanReversalPlan>> PlanDisbursementAsync(Guid loanId, CancellationToken cancellationToken)
    {
        var loan = await unitOfWork.LoanApplicationRepository.FindByIdAsync(loanId, cancellationToken).ConfigureAwait(false);

        if (loan is null)
        {
            return AppResponses.NotFound<LoanReversalPlan>("Loan not found.");
        }

        if (loan.OpeningBalanceCutoff is not null)
        {
            return Refuse("This loan was brought in when the SACCO started here, so its disbursement is not recorded here.");
        }

        if (loan.DisbursementDate is not { } disbursedAt)
        {
            return Refuse("This loan is not paid out.");
        }

        if (await unitOfWork.LoanRepaymentRepository
            .AnyAsync(r => r.LoanApplicationId == loan.Id && r.ReversedAt == null, cancellationToken)
            .ConfigureAwait(false))
        {
            return Refuse("Money has been received on this loan. Reverse its repayments and recoveries first.");
        }

        if (await unitOfWork.GuarantorRecoveryRepository
            .AnyAsync(r => r.LoanId == loan.Id && (r.Status == "AwaitingApproval" || r.Status == "Pending"), cancellationToken)
            .ConfigureAwait(false))
        {
            return Refuse("A guarantor recovery on this loan is not finished. Finish or cancel it first.");
        }

        if (await unitOfWork.CollectionCaseRepository
            .AnyAsync(
                c => c.LoanApplicationId == loan.Id
                    && (c.Status == CollectionCaseStatus.Open || c.Status == CollectionCaseStatus.EscalatedToLegal),
                cancellationToken)
            .ConfigureAwait(false))
        {
            return Refuse("This loan has an open collection case. Resolve it first.");
        }

        var charged = await unitOfWork.LoanRepaymentScheduleRepository
            .ListAsync(q => q.Where(s => s.LoanApplicationId == loan.Id && s.CancelledAt == null && s.InterestCharged > 0), cancellationToken)
            .ConfigureAwait(false);

        if (loan.OutstandingPrincipal != loan.PrincipalAmount || loan.OutstandingInterest != charged.Sum(instalment => instalment.InterestCharged))
        {
            return Refuse("The loan's balance does not match what was paid out. Ask Accounting to check it first.");
        }

        var pledges = await unitOfWork.LoanGuarantorRepository
            .ListAsync(
                q => q.Where(g => g.LoanApplicationId == loan.Id && g.Status == GuarantorStatus.Committed
                    && g.SavingsAccountId != null && g.ReservationExpiresAt != null),
                cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success(new LoanReversalPlan(
            LoanTransactionKind.Disbursement,
            loan,
            LoanJournals.DisbursementReference(loan),
            loan.PrincipalAmount,
            disbursedAt,
            loan.DisbursementRequestedBy ?? loan.UpdatedBy ?? loan.CreatedBy)
        {
            InterestReferences = [.. charged.Select(instalment => LoanJournals.InterestReference(loan, instalment))],
            BankingOperation = pledges.Count > 0 ? Uncommit : null,
            Pledges = pledges
        });
    }

    private async Task<AppResponse<LoanReversalPlan>> PlanRepaymentAsync(
        LoanTransactionKind kind, Guid repaymentId, bool isForCheckoff, CancellationToken cancellationToken)
    {
        var repayment = await unitOfWork.LoanRepaymentRepository.FindByIdAsync(repaymentId, cancellationToken).ConfigureAwait(false);

        // A recovery is recorded as a repayment with the recovery's identity, when Banking's answer arrives. Whoever approved the
        // recovery took the money, not whoever the answer was handled for.
        var recovery = await unitOfWork.GuarantorRecoveryRepository.FindByIdAsync(repaymentId, cancellationToken).ConfigureAwait(false);

        if (repayment is null || (recovery is not null) != (kind == LoanTransactionKind.GuarantorRecovery))
        {
            return AppResponses.NotFound<LoanReversalPlan>("Transaction not found.");
        }

        if (repayment.ReversedAt is not null)
        {
            return AppResponses.Conflict<LoanReversalPlan>(LoanReversalRules.AlreadyReversed);
        }

        if (!isForCheckoff && LoanReversalRules.WhyNever(repayment.ReceiptNumber) is { } never)
        {
            return Refuse(never);
        }

        var loan = await unitOfWork.LoanApplicationRepository.FindByIdAsync(repayment.LoanApplicationId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The repayment has no loan.");

        // Closing the loan released its guarantees, and the member owes again.
        var pledges = recovery is not null || loan.Status == LoanStatus.Closed
            ? await ListGuaranteesAsync(loan.Id, cancellationToken).ConfigureAwait(false)
            : [];

        if (recovery is not null && pledges.Count == 0)
        {
            return Refuse("The guarantees this recovery was taken from were not found.");
        }

        return AppResponses.Success(new LoanReversalPlan(
            kind,
            loan,
            LoanJournals.RepaymentReference(repayment),
            repayment.TotalAmount,
            repayment.PaymentDate,
            recovery?.ApprovedBy ?? repayment.CreatedBy)
        {
            BankingOperation = recovery is not null ? ReverseRecovery : pledges.Count > 0 ? Reinstate : null,
            Pledges = pledges
        });
    }

    /// <summary>The pledges that guaranteed the loan while it was owed, held now or released when it closed.</summary>
    private async Task<IReadOnlyList<LoanGuarantor>> ListGuaranteesAsync(Guid loanId, CancellationToken cancellationToken)
    {
        // One pledge took over from another only if the change was completed. The other one never held anything for the loan.
        var completed = await unitOfWork.GuarantorSecurityReviewRepository
            .ListAsync(
                q => q.Where(r => r.LoanId == loanId && r.Status == "Completed" && r.ReplacementPledgeId != null)
                    .Select(r => new { r.PledgeId, r.ReplacementPledgeId }),
                cancellationToken)
            .ConfigureAwait(false);

        var replaced = completed.Select(r => r.PledgeId).ToHashSet();
        var replacements = completed.Select(r => r.ReplacementPledgeId!.Value).ToHashSet();
        var pledges = await unitOfWork.LoanGuarantorRepository
            .ListAsync(
                q => q.Where(g => g.LoanApplicationId == loanId && g.SavingsAccountId != null && g.ReservationExpiresAt != null
                    && (g.Status == GuarantorStatus.Committed || g.Status == GuarantorStatus.Released
                        || g.Status == GuarantorStatus.ReleasePending)),
                cancellationToken)
            .ConfigureAwait(false);

        return [.. pledges.Where(g => !replaced.Contains(g.Id) && (g.ReplacesPledgeId is null || replacements.Contains(g.Id)))];
    }

    /// <summary>Banking must have settled everything else about the loan's guarantees first.</summary>
    private async Task<string?> FindGuaranteeProblemAsync(LoanApplication loan, CancellationToken cancellationToken)
    {
        if (loan.PendingRecoveryPrincipal > 0 || loan.PendingSecurityReviewId is not null)
        {
            return "Finish the loan's current guarantor recovery or security review first.";
        }

        return await unitOfWork.LoanGuarantorRepository
            .AnyAsync(g => g.LoanApplicationId == loan.Id && g.Status == GuarantorStatus.ReleasePending, cancellationToken)
            .ConfigureAwait(false)
            ? "Banking is still releasing this loan's guarantees. Try again in a minute."
            : null;
    }

    private static AppResponse<LoanReversalPlan> Refuse(string reason) =>
        AppResponses.Failure<LoanReversalPlan>(AppError.BusinessRule(reason));
}
