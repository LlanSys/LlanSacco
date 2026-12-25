using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.CheckOff.Entities;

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
}
