using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.CheckOff.Entities;

using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.CheckOff.Ledger;

internal static class EmployerJournals
{
    public static string Reference(EmployerPayment payment) => $"CHK-PAY-{payment.Id:N}";

    /// <summary>The bank receives what the employer owed.</summary>
    public static JournalPostingRequestedIntegrationEvent Paid(Employer employer, EmployerPayment payment, DateTimeOffset occurredAt) =>
        new(
            payment.TenantId,
            payment.Id,
            Reference(payment),
            $"Checkoff paid by {employer.Name}: {payment.Reference}",
            [
                new JournalPostingLine(
                    LedgerAccountSubjects.DefaultPaymentChannel,
                    Guid.Empty,
                    StandardChartOfAccounts.Bank,
                    payment.Amount,
                    0,
                    "Received from employer"),
                new JournalPostingLine(
                    CheckOffLedgerSubjects.EmployerReceivable,
                    Guid.Empty,
                    CheckOffStartingAccounts.EmployerReceivable,
                    0,
                    payment.Amount,
                    "No longer owed by employer")
            ],
            CheckOffLedgerSubjects.ModuleKey)
        { OccurredAt = occurredAt };

    /// <summary>The payment is cancelled, so the employer owes the amount again.</summary>
    public static JournalPostingRequestedIntegrationEvent Reversed(EmployerPayment payment, CheckoffReversal reversal, DateTimeOffset occurredAt) =>
        JournalPostingRequestedIntegrationEvent.Reversal(
            payment.TenantId,
            reversal.Id,
            Reference(payment),
            $"Reversal of {Reference(payment)}: {reversal.Reason}",
            CheckOffLedgerSubjects.ModuleKey,
            occurredAt);

    /// <summary>Why the payment cannot be reversed now, or null.</summary>
    public static async Task<AppError?> FindReversalProblemAsync(
        EmployerPayment payment, IPostedJournals postedJournals, CancellationToken cancellationToken)
    {
        if (payment.ReversedAt is not null)
        {
            return AppError.Conflict("This payment has already been reversed.");
        }

        var posted = await postedJournals.FindAsync([Reference(payment)], cancellationToken).ConfigureAwait(false);
        return posted.Count > 0
            ? null
            : AppError.BusinessRule("This payment is not in the ledger yet. Try again in a minute, or ask Accounting to post it first.");
    }
}
