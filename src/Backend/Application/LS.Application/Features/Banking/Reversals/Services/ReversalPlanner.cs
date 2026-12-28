using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Banking.Reversals.Contracts.Interfaces;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Banking.Reversals.Services;

/// <summary>
/// Decides whether a transaction can be reversed. The same checks run when a reversal is requested and again when it is
/// approved, because balances change in between.
/// </summary>
internal sealed class ReversalPlanner(IEnumerable<ITransactionReverser> reversers, IPostedJournals postedJournals)
{
    public const string NotInLedger = "This transaction is not in the ledger yet. Try again in a minute, or ask Accounting to post it first.";

    public async Task<AppResponse<ReversalPlan>> PlanAsync(ReversalStep step, CancellationToken cancellationToken)
    {
        if (BankingTransactionKinds.WhyNever(step.Kind, null) is { } never)
        {
            return AppResponses.Failure<ReversalPlan>(AppError.BusinessRule(never));
        }

        var plan = await reversers.Single(r => r.Reverses(step.Kind)).PlanAsync(step, cancellationToken).ConfigureAwait(false);

        if (plan is null)
        {
            return AppResponses.NotFound<ReversalPlan>("Transaction not found.");
        }

        if (plan.Transaction.ReversedAt is not null)
        {
            return AppResponses.Conflict<ReversalPlan>(BankingTransactionKinds.AlreadyReversed);
        }

        if (!step.IsForCheckoff && BankingTransactionKinds.WhyNever(step.Kind, plan.PaymentReference) is { } elsewhere)
        {
            return AppResponses.Failure<ReversalPlan>(AppError.BusinessRule(elsewhere));
        }

        var posted = await postedJournals.FindAsync([plan.JournalReference], cancellationToken).ConfigureAwait(false);

        if (posted.Count == 0)
        {
            return AppResponses.Failure<ReversalPlan>(AppError.BusinessRule(NotInLedger));
        }

        return plan.Problem is { } problem ? AppResponses.Failure<ReversalPlan>(problem) : AppResponses.Success(plan);
    }
}
