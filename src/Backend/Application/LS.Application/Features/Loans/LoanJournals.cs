using LS.Domain.Shared.ValueObjects;
using System.Globalization;
using LS.Application.Features.Loans.LoanProducts;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Loans.Entities;

namespace LS.Application.Features.Loans;

/// <summary>
/// The double entries for loans. Principal is money members owe the SACCO, so lending raises it and repaying lowers it.
/// Interest is income on the day it falls due and is owed until it is paid. Penalties are income when paid.
/// </summary>
internal static class LoanJournals
{
    /// <summary>The loan number, with a counter once an earlier disbursement was reversed, so each has its own journal.</summary>
    public static string DisbursementReference(LoanApplication loan) =>
        loan.ReversedDisbursements == 0
            ? loan.ApplicationNumber
            : string.Create(CultureInfo.InvariantCulture, $"{loan.ApplicationNumber}-{loan.ReversedDisbursements + 1}");

    public static string RepaymentReference(LoanRepayment repayment) => repayment.JournalReference ?? repayment.ReceiptNumber;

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
            DisbursementReference(loan),
            $"Loan Disbursement for Application {loan.Id}",
            At(lines, loan.DisbursementBranchId, loan.DisbursementCostCenterId),
            LoanLedgerSubjects.ModuleKey)
        { OccurredAt = loan.DisbursementDate!.Value };
    }

    /// <summary>Stays the same when the loan is paid out again, because each disbursement has a reference of its own.</summary>
    public static string InterestReference(LoanApplication loan, LoanRepaymentSchedule instalment) =>
        string.Create(CultureInfo.InvariantCulture, $"{DisbursementReference(loan)}-INT-{instalment.InstallmentNumber}");

    /// <summary>A month's interest falls due.</summary>
    public static JournalPostingRequestedIntegrationEvent InterestCharge(LoanApplication loan, LoanRepaymentSchedule instalment)
    {
        JournalPostingLine[] lines =
        [
            InterestOwed(instalment.InterestCharged, 0, "Loan interest due from the member"),
            new(LoanLedgerSubjects.LoanProduct, loan.LoanProductId, null, 0, instalment.InterestCharged, "Loan interest earned", UsesInterestAccount: true)
        ];

        return new(
            loan.TenantId,
            instalment.Id,
            InterestReference(loan, instalment),
            string.Create(CultureInfo.InvariantCulture, $"Interest on loan {loan.ApplicationNumber}, instalment {instalment.InstallmentNumber}"),
            At(lines, loan.DisbursementBranchId, loan.DisbursementCostCenterId),
            LoanLedgerSubjects.ModuleKey)
        { OccurredAt = KenyaTime.StartOf(instalment.ChargedOn!.Value) };
    }

    public static JournalPostingRequestedIntegrationEvent Repayment(
        LoanApplication loan,
        LoanRepayment repayment,
        Guid? branchId = null,
        Guid? costCenterId = null,
        Guid? paymentChannelAccountId = null,
        LedgerSubjectKey? receivedFrom = null)
    {
        var lines = new List<JournalPostingLine>
        {
            receivedFrom is null
                ? Channel(repayment.TotalAmount, 0, "Loan repayment received", paymentChannelAccountId)
                : new(receivedFrom.Subject, receivedFrom.SubjectId, receivedFrom.StandardAccountCode, repayment.TotalAmount, 0, "Deducted for a loan")
        };

        if (repayment.PrincipalComponent > 0)
        {
            lines.Add(Principal(loan, 0, repayment.PrincipalComponent, "Loan principal repaid"));
        }

        if (repayment.InterestComponent > 0)
        {
            lines.Add(InterestOwed(0, repayment.InterestComponent, "Loan interest received"));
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
            RepaymentReference(repayment),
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
            RepaymentReference(repayment),
            "Approved guarantor principal recovery",
            [.. savingsTaken, Principal(loan, 0, repayment.TotalAmount, "Reduce borrower principal receivable")],
            LoanLedgerSubjects.ModuleKey)
        { OccurredAt = repayment.PaymentDate };
    }

    // No standard account: a loan product is never posted to a guessed account.
    private static JournalPostingLine Principal(LoanApplication loan, decimal debit, decimal credit, string description) =>
        new(LoanLedgerSubjects.LoanProduct, loan.LoanProductId, null, debit, credit, description);

    private static JournalPostingLine InterestOwed(decimal debit, decimal credit, string description) =>
        new(LoanLedgerSubjects.InterestReceivable, Guid.Empty, LoanStartingAccounts.InterestReceivable, debit, credit, description);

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
