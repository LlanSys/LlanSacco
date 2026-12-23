using LS.Application.Features.Loans.LoanProducts;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Loans.Entities;

namespace LS.Application.Features.Loans;

/// <summary>
/// The double entries for loans. Principal is money members owe the SACCO, so lending raises it and repaying lowers it.
/// Interest and penalties are income, never a reduction of principal.
/// </summary>
internal static class LoanJournals
{
    public static JournalPostingRequestedIntegrationEvent Disbursement(LoanApplication loan)
    {
        JournalPostingLine[] lines =
        [
            Principal(loan, loan.PrincipalAmount, 0, "Loan principal disbursed"),
            Channel(0, loan.PrincipalAmount, "Loan proceeds paid out", loan.DisbursementPaymentChannelGlAccountId)
        ];

        return new(
            loan.TenantId,
            loan.Id,
            loan.ApplicationNumber,
            $"Loan Disbursement for Application {loan.Id}",
            At(lines, loan.DisbursementBranchId, loan.DisbursementCostCenterId),
            LoanLedgerSubjects.ModuleKey)
        { OccurredAt = loan.DisbursementDate!.Value };
    }

    public static JournalPostingRequestedIntegrationEvent Repayment(
        LoanApplication loan,
        LoanRepayment repayment,
        Guid? branchId = null,
        Guid? costCenterId = null,
        Guid? paymentChannelAccountId = null)
    {
        var lines = new List<JournalPostingLine>
        {
            Channel(repayment.TotalAmount, 0, "Loan repayment received", paymentChannelAccountId)
        };

        if (repayment.PrincipalComponent > 0)
        {
            lines.Add(Principal(loan, 0, repayment.PrincipalComponent, "Loan principal repaid"));
        }

        if (repayment.InterestComponent > 0)
        {
            lines.Add(new JournalPostingLine(
                LoanLedgerSubjects.LoanProduct,
                loan.LoanProductId,
                null,
                0,
                repayment.InterestComponent,
                "Loan interest received",
                UsesInterestAccount: true));
        }

        if (repayment.PenaltyComponent > 0)
        {
            lines.Add(new JournalPostingLine(
                LedgerAccountSubjects.PenaltyIncome,
                Guid.Empty,
                StandardChartOfAccounts.PenaltyIncome,
                0,
                repayment.PenaltyComponent,
                "Loan penalty received"));
        }

        return new(
            loan.TenantId,
            repayment.Id,
            repayment.ReceiptNumber,
            $"Loan Repayment for Application {loan.Id}",
            At(lines, branchId, costCenterId),
            LoanLedgerSubjects.ModuleKey)
        { OccurredAt = repayment.PaymentDate };
    }

    /// <summary>Guarantors' savings pay principal. No cash moves.</summary>
    /// <param name="savingsTaken">The lines lowering the guarantors' savings, from Banking.</param>
    public static JournalPostingRequestedIntegrationEvent Recovery(
        LoanApplication loan,
        LoanRepayment repayment,
        IReadOnlyList<JournalPostingLine> savingsTaken)
    {
        if (savingsTaken.Sum(line => line.Debit) != repayment.TotalAmount)
        {
            throw new InvalidOperationException("The guarantor savings taken do not add up to the recovery.");
        }

        return new(
            loan.TenantId,
            repayment.Id,
            repayment.ReceiptNumber,
            "Approved guarantor principal recovery",
            [.. savingsTaken, Principal(loan, 0, repayment.TotalAmount, "Reduce borrower principal receivable")],
            LoanLedgerSubjects.ModuleKey)
        { OccurredAt = repayment.PaymentDate };
    }

    // No standard account: a loan product is never posted to a guessed account.
    private static JournalPostingLine Principal(LoanApplication loan, decimal debit, decimal credit, string description) =>
        new(LoanLedgerSubjects.LoanProduct, loan.LoanProductId, null, debit, credit, description);

    private static JournalPostingLine Channel(decimal debit, decimal credit, string description, Guid? accountId) =>
        new(
            LedgerAccountSubjects.DefaultPaymentChannel,
            Guid.Empty,
            StandardChartOfAccounts.Bank,
            debit,
            credit,
            description,
            AccountId: accountId);

    private static JournalPostingLine[] At(IEnumerable<JournalPostingLine> lines, Guid? branchId, Guid? costCenterId) =>
        [.. lines.Select(line => line with { BranchId = branchId, CostCenterId = costCenterId })];
}
