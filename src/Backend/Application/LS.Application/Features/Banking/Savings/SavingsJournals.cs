using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.Savings.Entities;

namespace LS.Application.Features.Banking.Savings;

/// <summary>
/// The double entries for savings movements. Member savings are money the SACCO owes, so a deposit raises cash and that
/// liability together; a withdrawal lowers both, and any fee moves from the member's savings to income. Interest is a cost to
/// the SACCO that raises what it owes members.
/// </summary>
internal static class SavingsJournals
{
    private const string BankAccount = "1010";
    private const string NonWithdrawableDeposits = "2000";
    private const string WithdrawableSavings = "2010";
    private const string FeeIncome = "4100";
    private const string FinancialExpenses = "5200";

    public static JournalPostingRequestedIntegrationEvent Deposit(Guid tenantId, SavingsProduct product, SavingsTransaction deposit) =>
        Journal(
            tenantId,
            deposit,
            "SAV-DEP",
            $"Savings deposit: {product.Name}",
            [
                Channel(debit: deposit.Amount, credit: 0, "Deposit received"),
                MemberSavings(product, debit: 0, credit: deposit.Amount, "Added to member savings")
            ]);

    public static JournalPostingRequestedIntegrationEvent Withdrawal(Guid tenantId, SavingsProduct product, SavingsTransaction withdrawal, decimal fee)
    {
        var lines = new List<JournalPostingLine>
        {
            MemberSavings(product, debit: withdrawal.Amount + fee, credit: 0, "Taken from member savings"),
            Channel(debit: 0, credit: withdrawal.Amount, "Withdrawal paid")
        };

        if (fee > 0)
        {
            lines.Add(new JournalPostingLine(LedgerAccountSubjects.FeeIncome, Guid.Empty, FeeIncome, 0, fee, "Withdrawal fee"));
        }

        return Journal(tenantId, withdrawal, "SAV-WDL", $"Savings withdrawal: {product.Name}", lines);
    }

    /// <summary>One journal for a product's whole interest batch; the amount is the sum credited to its members.</summary>
    public static JournalPostingRequestedIntegrationEvent Interest(
        Guid tenantId,
        SavingsProduct product,
        Guid batchId,
        DateOnly accrualDate,
        decimal amount,
        DateTimeOffset occurredAt) =>
        new(
            tenantId,
            batchId,
            $"SAV-INT-{batchId:N}",
            $"Savings interest: {product.Name}, {accrualDate:yyyy-MM-dd}",
            [
                new JournalPostingLine(
                    LedgerAccountSubjects.SavingsProduct,
                    product.Id,
                    FinancialExpenses,
                    amount,
                    0,
                    "Interest earned by members",
                    UsesInterestAccount: true),
                MemberSavings(product, debit: 0, credit: amount, "Added to member savings")
            ])
        { OccurredAt = occurredAt };

    private static JournalPostingLine Channel(decimal debit, decimal credit, string description) =>
        new(LedgerAccountSubjects.DefaultPaymentChannel, Guid.Empty, BankAccount, debit, credit, description);

    private static JournalPostingLine MemberSavings(SavingsProduct product, decimal debit, decimal credit, string description) =>
        new(
            LedgerAccountSubjects.SavingsProduct,
            product.Id,
            product.AllowsWithdrawals ? WithdrawableSavings : NonWithdrawableDeposits,
            debit,
            credit,
            description);

    private static JournalPostingRequestedIntegrationEvent Journal(
        Guid tenantId,
        SavingsTransaction transaction,
        string prefix,
        string description,
        IReadOnlyList<JournalPostingLine> lines) =>
        new(tenantId, transaction.Id, $"{prefix}-{transaction.Id:N}", description, lines) { OccurredAt = transaction.CreatedAt };
}
