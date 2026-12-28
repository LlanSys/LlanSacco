using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Features.Loans.Reversals.Enums;

namespace LS.Application.Features.Loans.Reversals.Services;

/// <summary>The checks of <see cref="LoanReversalPlanner"/> for a whole batch at once.</summary>
internal sealed class CheckoffRepaymentReversals(ILoansUnitOfWork unitOfWork, LoanReversalPlanner planner, IPostedJournals postedJournals)
    : ICheckoffRepaymentReversals
{
    public async Task<IReadOnlyDictionary<string, CheckoffPaymentCheck>> CheckAsync(
        IReadOnlyCollection<string> receiptNumbers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(receiptNumbers);
        var checks = new Dictionary<string, CheckoffPaymentCheck>(StringComparer.Ordinal);

        foreach (var chunk in receiptNumbers.Where(CheckoffPayments.IsCheckoff).Distinct(StringComparer.Ordinal).Chunk(500))
        {
            var repayments = await unitOfWork.LoanRepaymentRepository
                .ListAsync(q => q.Where(r => chunk.Contains(r.ReceiptNumber)), cancellationToken)
                .ConfigureAwait(false);

            var loanIds = repayments.Select(repayment => repayment.LoanApplicationId).Distinct().ToArray();
            var loans = (await unitOfWork.LoanApplicationRepository
                .ListAsync(q => q.Where(loan => loanIds.Contains(loan.Id)), cancellationToken)
                .ConfigureAwait(false))
                .ToDictionary(loan => loan.Id);

            var references = repayments.ConvertAll(LoanJournals.RepaymentReference);
            var waiting = (await unitOfWork.LoanReversalRepository
                .ListAsync(
                    q => q.Where(r => references.Contains(r.JournalReference) && r.Status == LoanReversalStatus.WaitingForBanking)
                        .Select(r => r.JournalReference),
                    cancellationToken)
                .ConfigureAwait(false))
                .ToHashSet(StringComparer.Ordinal);

            var posted = await postedJournals.FindAsync(references, cancellationToken).ConfigureAwait(false);

            foreach (var repayment in repayments)
            {
                var reference = LoanJournals.RepaymentReference(repayment);
                var state = repayment.ReversedAt is not null ? CheckoffPaymentState.Reversed
                    : waiting.Contains(reference) ? CheckoffPaymentState.WaitingForBanking
                    : CheckoffPaymentState.Posted;

                checks[repayment.ReceiptNumber] = new CheckoffPaymentCheck(
                    repayment.TotalAmount,
                    state,
                    state == CheckoffPaymentState.Posted
                        ? await FindProblemAsync(repayment, loans[repayment.LoanApplicationId], posted.Contains(reference), cancellationToken)
                            .ConfigureAwait(false)
                        : null);
            }
        }

        return checks;
    }

    private async Task<string?> FindProblemAsync(LoanRepayment repayment, LoanApplication loan, bool isPosted, CancellationToken cancellationToken)
    {
        // Only a closed loan has guarantees to hold again, which needs a look at each of them.
        if (loan.Status == LoanStatus.Closed)
        {
            return (await planner
                .PlanAsync(LoanTransactionKind.Repayment, repayment.Id, cancellationToken, isForCheckoff: true)
                .ConfigureAwait(false))
                .Error?
                .Message;
        }

        return LoanReversalRules.WhyLocked(loan)?.Message ?? (isPosted ? null : LoanReversalPlanner.NotInLedger);
    }
}
