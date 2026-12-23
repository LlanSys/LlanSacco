using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Ledger;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Features.Banking.FOSA.Enums;

namespace LS.Application.Features.Banking.FOSA;

/// <summary>
/// The double entries for teller cash. Tills and vaults are one cash account, so moving money between them posts nothing.
/// A till that does not match its count is corrected to the count: a shortage is recoverable, and an overage is held, until
/// someone finds out why.
/// </summary>
internal static class FosaJournals
{
    public static string Reference(FosaTransaction transaction) => $"FOSA-{transaction.Id:N}";

    public static string Reference(CashMovement movement) => $"CASH-{movement.Id:N}";

    public static JournalPostingRequestedIntegrationEvent Cash(Guid tenantId, FosaTransaction transaction)
    {
        var deposited = transaction.Type == OtcTransactionType.CashDeposit ? transaction.Amount : 0;
        var withdrawn = transaction.Amount - deposited;

        return new(
            tenantId,
            transaction.Id,
            Reference(transaction),
            withdrawn == 0 ? "Cash deposit at the counter" : "Cash withdrawal at the counter",
            [
                CashInHand(deposited, withdrawn, "Teller cash"),
                new JournalPostingLine(
                    BankingLedgerSubjects.CurrentAccounts,
                    Guid.Empty,
                    BankingStartingAccounts.MemberSavings,
                    withdrawn,
                    deposited,
                    "Member FOSA account")
            ],
            BankingLedgerSubjects.ModuleKey)
        { OccurredAt = transaction.CreatedAt };
    }

    /// <summary>Cash collected from, or taken to, the bank.</summary>
    public static JournalPostingRequestedIntegrationEvent Bank(Guid tenantId, CashMovement movement)
    {
        var collected = movement.Type == CashMovementType.BankToVault ? movement.Amount : 0;
        var banked = movement.Amount - collected;

        return new(
            tenantId,
            movement.Id,
            Reference(movement),
            banked == 0 ? "Cash collected from the bank" : "Cash taken to the bank",
            [
                CashInHand(collected, banked, "Vault cash"),
                new JournalPostingLine(
                    LedgerAccountSubjects.DefaultPaymentChannel,
                    Guid.Empty,
                    StandardChartOfAccounts.Bank,
                    banked,
                    collected,
                    movement.Reference)
            ],
            BankingLedgerSubjects.ModuleKey)
        { OccurredAt = movement.CreatedAt };
    }

    public static JournalPostingRequestedIntegrationEvent TillVariance(Guid tenantId, TellerTill till, TillBalancingRecord count)
    {
        var over = Math.Max(count.Variance, 0);
        var shortage = Math.Max(-count.Variance, 0);

        return new(
            tenantId,
            count.Id,
            $"TILL-{count.Id:N}",
            $"Till {(over > 0 ? "overage" : "shortage")}: {till.TillName}",
            [
                CashInHand(over, shortage, "Corrected to the cash counted"),
                over > 0
                    ? new JournalPostingLine(
                        LedgerAccountSubjects.CashOverages,
                        Guid.Empty,
                        StandardChartOfAccounts.UnallocatedFunds,
                        0,
                        over,
                        "Till overage to be explained")
                    : new JournalPostingLine(
                        LedgerAccountSubjects.CashShortages,
                        Guid.Empty,
                        StandardChartOfAccounts.AccountsReceivable,
                        shortage,
                        0,
                        "Till shortage to be recovered")
            ],
            BankingLedgerSubjects.ModuleKey)
        { OccurredAt = count.CreatedAt };
    }

    private static JournalPostingLine CashInHand(decimal debit, decimal credit, string description) =>
        new(LedgerAccountSubjects.CashInHand, Guid.Empty, StandardChartOfAccounts.CashInHand, debit, credit, description);
}
