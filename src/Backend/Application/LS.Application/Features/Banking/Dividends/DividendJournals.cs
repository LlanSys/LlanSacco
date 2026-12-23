using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Banking.Savings;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.Dividends.Entities;
using LS.Domain.Features.Banking.Savings.Entities;

namespace LS.Application.Features.Banking.Dividends;

/// <summary>
/// The double entries for dividends. A dividend is not a cost: approval takes it out of retained earnings and owes it to
/// members, and payment turns what is owed into savings, less the tax kept for the tax authority.
/// </summary>
internal static class DividendJournals
{
    /// <summary>Dated the approval, not the year it comes from: until members approve it, nothing is owed.</summary>
    public static JournalPostingRequestedIntegrationEvent Approved(DividendRun run, DateTimeOffset occurredAt) =>
        new(
            run.TenantId,
            run.Id,
            $"DIV-APR-{run.Id:N}",
            $"Dividend for {run.Year}",
            [
                new JournalPostingLine(
                    LedgerAccountSubjects.RetainedEarnings,
                    Guid.Empty,
                    StandardChartOfAccounts.RetainedEarnings,
                    run.TotalDividend,
                    0,
                    "Shared out to members"),
                DividendsPayable(0, run.TotalDividend, "Owed to members")
            ],
            BankingLedgerSubjects.ModuleKey)
        { OccurredAt = occurredAt };

    /// <summary>One journal for a batch of members.</summary>
    public static JournalPostingRequestedIntegrationEvent Paid(
        DividendRun run,
        SavingsProduct product,
        Guid batchId,
        decimal dividend,
        decimal tax,
        DateTimeOffset occurredAt)
    {
        var lines = new List<JournalPostingLine> { DividendsPayable(dividend, 0, "Paid to members") };

        if (dividend > tax)
        {
            lines.Add(SavingsJournals.MemberSavings(product, 0, dividend - tax, "Dividend added to member savings"));
        }

        if (tax > 0)
        {
            lines.Add(new JournalPostingLine(
                LedgerAccountSubjects.WithholdingTaxPayable,
                Guid.Empty,
                StandardChartOfAccounts.StatutoryDeductionsPayable,
                0,
                tax,
                "Withholding tax on dividends"));
        }

        return new(run.TenantId, batchId, $"DIV-PAY-{batchId:N}", $"Dividend paid for {run.Year}", lines, BankingLedgerSubjects.ModuleKey) { OccurredAt = occurredAt };
    }

    /// <summary>Dated the day it is recorded, because the year it comes from is already locked.</summary>
    public static JournalPostingRequestedIntegrationEvent Reserved(ReserveTransfer transfer, DateTimeOffset occurredAt) =>
        new(
            transfer.TenantId,
            transfer.Id,
            transfer.JournalReference,
            $"Statutory reserve for {transfer.Year}",
            [
                new JournalPostingLine(
                    LedgerAccountSubjects.RetainedEarnings,
                    Guid.Empty,
                    StandardChartOfAccounts.RetainedEarnings,
                    transfer.Amount,
                    0,
                    "Moved to the statutory reserve"),
                new JournalPostingLine(
                    BankingLedgerSubjects.StatutoryReserve,
                    Guid.Empty,
                    BankingStartingAccounts.StatutoryReserve,
                    0,
                    transfer.Amount,
                    "Set aside from the surplus")
            ],
            BankingLedgerSubjects.ModuleKey)
        { OccurredAt = occurredAt };

    private static JournalPostingLine DividendsPayable(decimal debit, decimal credit, string description) =>
        new(BankingLedgerSubjects.DividendsPayable, Guid.Empty, BankingStartingAccounts.DividendsPayable, debit, credit, description);
}
