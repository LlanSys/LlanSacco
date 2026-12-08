using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Entities;

namespace LS.Application.Features.Banking.Savings;

/// <summary>
/// The double entries for savings movements. Member savings are money the SACCO owes, so a deposit raises cash and that
/// liability together; a withdrawal lowers both, and any fee moves from the member's savings to income. Interest is a
/// cost to the SACCO as it is earned, owed to members until it is paid into their savings.
/// </summary>
internal static class SavingsJournals
{
    private const string BankAccount = "1010";
    private const string NonWithdrawableDeposits = "2000";
    private const string WithdrawableSavings = "2010";
    private const string FeeIncome = "4100";
    private const string FinancialExpenses = "5200";

    /// <summary>The standard account holding what members have saved in the product.</summary>
    public static string MemberAccountCode(SavingsProduct product) =>
        product.AllowsWithdrawals ? WithdrawableSavings : NonWithdrawableDeposits;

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

    /// <summary>A day's estimated interest: a cost now, owed to members until the year's interest is paid.</summary>
    public static JournalPostingRequestedIntegrationEvent InterestAccrued(
        Guid tenantId,
        SavingsProduct product,
        SavingsInterestAccrual accrual) =>
        new(
            tenantId,
            accrual.Id,
            $"SAV-INT-{accrual.Id:N}",
            $"Savings interest: {product.Name}, {accrual.AccruedOn:yyyy-MM-dd}",
            [
                InterestExpense(product, accrual.Amount, 0),
                InterestPayable(0, accrual.Amount, "Owed to members")
            ])
        { OccurredAt = SavingsInterestMath.EndOfDay(accrual.AccruedOn).AddSeconds(-1) };

    /// <summary>
    /// The difference between the year's approved interest and the daily estimates, dated the last day of that year. Positive
    /// when more is due than was estimated.
    /// </summary>
    public static JournalPostingRequestedIntegrationEvent InterestAdjusted(
        Guid tenantId,
        SavingsProduct product,
        SavingsInterestRun run,
        DateOnly lastDay,
        decimal difference)
    {
        var increase = Math.Max(difference, 0);
        var decrease = Math.Max(-difference, 0);

        return new(
            tenantId,
            run.Id,
            $"SAV-INA-{run.Id:N}",
            $"Savings interest for {run.Year} at the approved rate: {product.Name}",
            [
                InterestExpense(product, increase, decrease),
                InterestPayable(decrease, increase, "Corrected to the approved amount")
            ])
        { OccurredAt = SavingsInterestMath.EndOfDay(lastDay).AddSeconds(-1) };
    }

    /// <summary>One journal for a batch of members: what was owed becomes savings, less the tax kept for the tax authority.</summary>
    public static JournalPostingRequestedIntegrationEvent InterestPaid(
        Guid tenantId,
        SavingsProduct product,
        int year,
        Guid batchId,
        decimal interest,
        decimal tax,
        DateTimeOffset occurredAt)
    {
        var lines = new List<JournalPostingLine> { InterestPayable(interest, 0, "Paid to members") };

        if (interest > tax)
        {
            lines.Add(MemberSavings(product, debit: 0, credit: interest - tax, "Interest added to member savings"));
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

        return new(tenantId, batchId, $"SAV-INP-{batchId:N}", $"Savings interest paid for {year}: {product.Name}", lines)
        {
            OccurredAt = occurredAt
        };
    }

    private static JournalPostingLine InterestExpense(SavingsProduct product, decimal debit, decimal credit) =>
        new(
            LedgerAccountSubjects.SavingsProduct,
            product.Id,
            FinancialExpenses,
            debit,
            credit,
            "Interest earned by members",
            UsesInterestAccount: true);

    private static JournalPostingLine InterestPayable(decimal debit, decimal credit, string description) =>
        new(LedgerAccountSubjects.InterestPayable, Guid.Empty, StandardChartOfAccounts.InterestPayable, debit, credit, description);

    private static JournalPostingLine Channel(decimal debit, decimal credit, string description) =>
        new(LedgerAccountSubjects.DefaultPaymentChannel, Guid.Empty, BankAccount, debit, credit, description);

    private static JournalPostingLine MemberSavings(SavingsProduct product, decimal debit, decimal credit, string description) =>
        new(
            LedgerAccountSubjects.SavingsProduct,
            product.Id,
            MemberAccountCode(product),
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
