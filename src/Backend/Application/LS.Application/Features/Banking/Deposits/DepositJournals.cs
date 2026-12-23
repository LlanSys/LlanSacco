using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Ledger;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;

namespace LS.Application.Features.Banking.Deposits;

/// <summary>
/// The double entries for fixed and recurring deposits. The deposit is money owed to the member. Interest is a cost as it is
/// earned, owed separately until maturity, when it joins the deposit. Forfeited interest reverses that cost.
/// </summary>
internal static class DepositJournals
{
    /// <summary>The ledger reference of a deposit or withdrawal.</summary>
    public static string Reference(DepositTransaction transaction) =>
        $"{(transaction.Type == DepositTransactionType.Deposit ? "DEP-IN" : "DEP-OUT")}-{transaction.Id:N}";

    public static JournalPostingRequestedIntegrationEvent Deposit(Guid tenantId, DepositProduct product, DepositTransaction deposit) =>
        new(
            tenantId,
            deposit.Id,
            Reference(deposit),
            $"Deposit received: {product.Name}",
            [
                Channel(deposit.Amount, 0, "Deposit received"),
                Principal(product.Id, 0, deposit.Amount, "Added to member deposit")
            ],
            BankingLedgerSubjects.ModuleKey)
        { OccurredAt = deposit.CreatedAt };

    public static JournalPostingRequestedIntegrationEvent Withdrawal(
        Guid tenantId,
        DepositProduct product,
        DepositTransaction withdrawal,
        decimal penalty)
    {
        var lines = new List<JournalPostingLine>
        {
            Principal(product.Id, withdrawal.Amount + penalty, 0, "Taken from member deposit"),
            Channel(0, withdrawal.Amount, "Withdrawal paid")
        };

        if (penalty > 0)
        {
            lines.Add(new JournalPostingLine(
                LedgerAccountSubjects.PenaltyIncome,
                Guid.Empty,
                StandardChartOfAccounts.PenaltyIncome,
                0,
                penalty,
                "Early withdrawal penalty"));
        }

        return new(tenantId, withdrawal.Id, Reference(withdrawal), $"Deposit withdrawal: {product.Name}", lines, BankingLedgerSubjects.ModuleKey)
        {
            OccurredAt = withdrawal.CreatedAt
        };
    }

    /// <summary>Interest earned since the last posting; negative when members gave some up.</summary>
    public static JournalPostingRequestedIntegrationEvent InterestChanged(
        Guid tenantId,
        Guid productId,
        decimal change,
        DateTimeOffset occurredAt,
        string? description = null)
    {
        var sourceId = Guid.CreateVersion7();
        var earned = Math.Max(change, 0);
        var forfeited = Math.Max(-change, 0);

        return new(
            tenantId,
            sourceId,
            $"DEP-INT-{sourceId:N}",
            description ?? (change > 0 ? "Deposit interest earned by members" : "Deposit interest given up on early withdrawal"),
            [
                new JournalPostingLine(
                    BankingLedgerSubjects.DepositProduct,
                    productId,
                    StandardChartOfAccounts.FinancialExpenses,
                    earned,
                    forfeited,
                    "Deposit interest",
                    UsesInterestAccount: true),
                InterestPayable(forfeited, earned, "Owed to members")
            ],
            BankingLedgerSubjects.ModuleKey)
        { OccurredAt = occurredAt };
    }

    /// <summary>What was owed joins the deposits, less the tax kept for the tax authority.</summary>
    public static JournalPostingRequestedIntegrationEvent InterestPaid(
        Guid tenantId,
        Guid productId,
        decimal interest,
        decimal tax,
        DateTimeOffset occurredAt)
    {
        var sourceId = Guid.CreateVersion7();
        var lines = new List<JournalPostingLine> { InterestPayable(interest, 0, "Paid to members") };

        if (interest > tax)
        {
            lines.Add(Principal(productId, 0, interest - tax, "Added to member deposits"));
        }

        if (tax > 0)
        {
            lines.Add(new JournalPostingLine(
                LedgerAccountSubjects.WithholdingTaxPayable,
                Guid.Empty,
                StandardChartOfAccounts.StatutoryDeductionsPayable,
                0,
                tax,
                "Withholding tax on interest"));
        }

        return new(tenantId, sourceId, $"DEP-MAT-{sourceId:N}", "Interest on matured deposits", lines, BankingLedgerSubjects.ModuleKey) { OccurredAt = occurredAt };
    }

    private static JournalPostingLine Channel(decimal debit, decimal credit, string description) =>
        new(LedgerAccountSubjects.DefaultPaymentChannel, Guid.Empty, StandardChartOfAccounts.Bank, debit, credit, description);

    private static JournalPostingLine Principal(Guid productId, decimal debit, decimal credit, string description) =>
        new(BankingLedgerSubjects.DepositProduct, productId, BankingStartingAccounts.FixedDeposits, debit, credit, description);

    private static JournalPostingLine InterestPayable(decimal debit, decimal credit, string description) =>
        new(BankingLedgerSubjects.InterestPayable, Guid.Empty, BankingStartingAccounts.InterestPayable, debit, credit, description);
}
