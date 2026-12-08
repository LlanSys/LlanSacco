using LS.Application.Features.Loans.LoanProducts;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Cutover.OpeningBalances.Services;
using LS.Domain.Features.Cutover.Entities;
using LS.Domain.Features.Cutover.Enums;

namespace LS.Tests.Unit.Features.Cutover;

/// <summary>
/// The acceptance pack's synthetic opening book (reference-sacco-acceptance-fixtures.json → financeBook): KES 820,000
/// of opening debits and credits, three members whose savings, deposits, shares and loans reconcile to the controls.
/// </summary>
public class OpeningBalanceDryRunTests
{
    private static readonly DateTimeOffset Cutoff = new(2026, 11, 30, 21, 0, 0, TimeSpan.Zero);

    private readonly Guid _savingsProduct = Guid.CreateVersion7();
    private readonly Guid _depositProduct = Guid.CreateVersion7();
    private readonly Guid _shareProduct = Guid.CreateVersion7();
    private readonly Guid _loanProduct = Guid.CreateVersion7();

    private readonly Dictionary<string, OpeningBalanceGlAccount> _gl = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BANK"] = Gl("BANK", "Asset"),
        ["CASH"] = Gl("CASH", "Asset"),
        ["LOAN_PRINCIPAL"] = Gl("LOAN_PRINCIPAL", "Asset"),
        ["MEMBER_SAVINGS"] = Gl("MEMBER_SAVINGS", "Liability"),
        ["MEMBER_DEPOSITS"] = Gl("MEMBER_DEPOSITS", "Liability"),
        ["SHARE_CAPITAL"] = Gl("SHARE_CAPITAL", "Equity"),
        ["RETAINED_SURPLUS"] = Gl("RETAINED_SURPLUS", "Equity")
    };

    [Fact]
    public void The_reference_opening_book_passes_with_every_control_reconciled()
    {
        var (batch, rows) = ReferenceBook();

        var result = OpeningBalanceDryRun.Run(batch, rows, Lookups());

        Assert.Equal(0, result.ExceptionCount);
        Assert.Equal(0, result.ControlDifferenceCount);
        Assert.Equal((820000m, 820000m), (result.Report.LedgerDebits, result.Report.LedgerCredits));
        Assert.All(rows, r => Assert.Equal(OpeningBalanceRowStatus.Validated, r.Status));
        Assert.Equal(
            new[] { ("LOAN_PRINCIPAL", 300000m), ("MEMBER_DEPOSITS", 400000m), ("MEMBER_SAVINGS", 250000m), ("SHARE_CAPITAL", 100000m) },
            result.Report.Controls.Select(c => (c.AccountCode, c.SubledgerTotal)));

        Assert.All(result.Report.Controls, c => Assert.Equal(0, c.Difference));
    }

    [Fact]
    public void A_member_total_that_disagrees_with_the_trial_balance_is_a_control_difference()
    {
        var (batch, rows) = ReferenceBook();
        rows.Single(r => r.SourceRowId == "SAV-M01").Amount = 100500;

        var result = OpeningBalanceDryRun.Run(batch, rows, Lookups());

        Assert.Equal(0, result.ExceptionCount);
        Assert.Equal(1, result.ControlDifferenceCount);
        Assert.Equal(-500m, result.Report.Controls.Single(c => c.AccountCode == "MEMBER_SAVINGS").Difference);
    }

    [Fact]
    public void An_unbalanced_or_missing_trial_balance_is_a_control_difference()
    {
        var (batch, rows) = ReferenceBook();
        rows.Single(r => r.SourceRowId == "TB-BANK").Debit = 499000;
        Assert.True(OpeningBalanceDryRun.Run(batch, rows, Lookups()).ControlDifferenceCount > 0);

        var (memberOnly, memberRows) = ReferenceBook();
        var withoutLedger = memberRows.Where(r => r.Kind != OpeningBalanceRowKind.LedgerLine).ToList();
        Assert.True(OpeningBalanceDryRun.Run(memberOnly, withoutLedger, Lookups()).ControlDifferenceCount > 0);
    }

    [Theory]
    [InlineData("SAV-M01", "member", "Unknown member number")]
    [InlineData("SAV-M01", "product", "Unknown savings product code")]
    [InlineData("SAV-M01", "amount", "The amount must be positive")]
    [InlineData("TB-BANK", "account", "Unknown GL account code")]
    [InlineData("TB-BANK", "both-sides", "exactly one positive debit or credit")]
    [InlineData("DEP-M01", "matured", "must mature after the cutoff")]
    [InlineData("LN-M01", "due-before-cutoff", "next instalment must fall after the cutoff")]
    [InlineData("LN-M01", "over-original", "no more than the original principal")]
    public void Bad_rows_are_exceptions_with_a_reason(string sourceRowId, string fault, string expectedReason)
    {
        var (batch, rows) = ReferenceBook();
        var row = rows.Single(r => r.SourceRowId == sourceRowId);

        switch (fault)
        {
            case "member":
                row.MemberNumber = "UNKNOWN";
                break;
            case "product":
                row.ProductCode = "NOPE";
                break;
            case "amount":
                row.Amount = 0;
                break;
            case "account":
                row.AccountCode = "NOPE";
                break;
            case "both-sides":
                row.Credit = 1;
                break;
            case "matured":
                row.MaturityDate = Cutoff.AddDays(-1);
                break;
            case "due-before-cutoff":
                row.NextDueDate = Cutoff;
                break;
            case "over-original":
                row.Amount = row.OriginalPrincipal + 1;
                break;
        }

        var result = OpeningBalanceDryRun.Run(batch, rows, Lookups());

        Assert.Equal(1, result.ExceptionCount);
        Assert.Equal(OpeningBalanceRowStatus.Exception, row.Status);
        Assert.Contains(expectedReason, row.ExceptionReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_unmapped_product_is_an_exception_not_a_guess()
    {
        var (batch, rows) = ReferenceBook();
        var lookups = Lookups(withoutSavingsMapping: true);

        var result = OpeningBalanceDryRun.Run(batch, rows, lookups);

        Assert.All(
            rows.Where(r => r.Kind == OpeningBalanceRowKind.Savings),
            r => Assert.Contains("no ledger control account mapping", r.ExceptionReason, StringComparison.Ordinal));

        Assert.Equal(3, result.ExceptionCount);
    }

    [Fact]
    public void Two_openings_for_the_same_member_and_product_or_loan_number_are_both_flagged()
    {
        var (batch, rows) = ReferenceBook();
        rows.Add(Member(rows.Count + 1, "SAV-M01-DUP", OpeningBalanceRowKind.Savings, "M01", "SAV", 1));
        var loan = rows.Single(r => r.SourceRowId == "LN-M01");
        var copy = Member(rows.Count + 1, "LN-M01-DUP", OpeningBalanceRowKind.Loan, "M02", "LOAN", 1);
        copy.LoanNumber = loan.LoanNumber;
        copy.OriginalPrincipal = 10;
        copy.InterestRate = 12;
        copy.OriginalTermMonths = 12;
        copy.RemainingTermMonths = 6;
        copy.DisbursementDate = Cutoff.AddMonths(-6);
        copy.NextDueDate = Cutoff.AddDays(10);
        rows.Add(copy);

        var result = OpeningBalanceDryRun.Run(batch, rows, Lookups());

        Assert.Equal(4, result.ExceptionCount);
    }

    [Fact]
    public void Content_hash_changes_with_any_row_field_and_is_stable_otherwise()
    {
        var (batch, rows) = ReferenceBook();
        var first = OpeningBalanceContentHash.Compute(batch, rows);

        Assert.Equal(first, OpeningBalanceContentHash.Compute(batch, rows.AsEnumerable().Reverse()));
        rows[0].Amount += 0.01m;
        Assert.NotEqual(first, OpeningBalanceContentHash.Compute(batch, rows));
    }

    private (OpeningBalanceBatch Batch, List<OpeningBalanceRow> Rows) ReferenceBook()
    {
        var batch = new OpeningBalanceBatch { Cutoff = Cutoff, MappingVersion = "JAMII-1", PreparedBy = "maker", CreatedBy = "maker" };
        var rows = new List<OpeningBalanceRow>();
        void Add(OpeningBalanceRow row)
        {
            row.RowNumber = rows.Count + 1;
            row.BatchId = batch.Id;
            rows.Add(row);
        }

        foreach (var (member, savings, deposits, shares, loan) in new[]
                 {
                     ("M01", 100000m, 200000m, 60000m, 100000m),
                     ("M02", 90000m, 120000m, 25000m, 120000m),
                     ("M03", 60000m, 80000m, 15000m, 80000m)
                 })
        {
            Add(Member(0, $"SAV-{member}", OpeningBalanceRowKind.Savings, member, "SAV", savings));
            var deposit = Member(0, $"DEP-{member}", OpeningBalanceRowKind.Deposit, member, "FD", deposits);
            deposit.MaturityDate = Cutoff.AddMonths(6);
            deposit.AccruedInterest = 0;
            Add(deposit);
            var holding = Member(0, $"SH-{member}", OpeningBalanceRowKind.Shares, member, "SHR", shares);
            holding.NumberOfShares = (int)(shares / 100);
            Add(holding);
            var l = Member(0, $"LN-{member}", OpeningBalanceRowKind.Loan, member, "LOAN", loan);
            l.LoanNumber = $"L-{member}";
            l.OriginalPrincipal = loan * 1.5m;
            l.InterestRate = 12;
            l.OriginalTermMonths = 24;
            l.RemainingTermMonths = 12;
            l.DisbursementDate = Cutoff.AddMonths(-12);
            l.NextDueDate = Cutoff.AddDays(5);
            l.InterestArrears = 0;
            Add(l);
        }

        foreach (var (code, debit, credit) in new[]
                 {
                     ("BANK", 500000m, 0m),
                     ("CASH", 20000m, 0m),
                     ("LOAN_PRINCIPAL", 300000m, 0m),
                     ("MEMBER_SAVINGS", 0m, 250000m),
                     ("MEMBER_DEPOSITS", 0m, 400000m),
                     ("SHARE_CAPITAL", 0m, 100000m),
                     ("RETAINED_SURPLUS", 0m, 70000m)
                 })
        {
            Add(new OpeningBalanceRow
            {
                SourceRowId = $"TB-{code}".Replace("_PRINCIPAL", string.Empty, StringComparison.Ordinal).Replace("MEMBER_", string.Empty, StringComparison.Ordinal),
                Kind = OpeningBalanceRowKind.LedgerLine,
                AccountCode = code,
                Debit = debit == 0 ? null : debit,
                Credit = credit == 0 ? null : credit,
                CreatedBy = "maker"
            });
        }

        rows.Single(r => r.AccountCode == "BANK").SourceRowId = "TB-BANK";
        return (batch, rows);
    }

    private static OpeningBalanceRow Member(int number, string id, OpeningBalanceRowKind kind, string member, string product, decimal amount) => new()
    {
        RowNumber = number,
        SourceRowId = id,
        Kind = kind,
        MemberNumber = member,
        ProductCode = product,
        Amount = amount,
        CreatedBy = "maker"
    };

    private OpeningBalanceLookups Lookups(bool withoutSavingsMapping = false)
    {
        var controls = new Dictionary<(string, Guid), Guid>
        {
            [(BankingLedgerSubjects.DepositProduct, _depositProduct)] = _gl["MEMBER_DEPOSITS"].Id,
            [(BankingLedgerSubjects.ShareProduct, _shareProduct)] = _gl["SHARE_CAPITAL"].Id,
            [(LoanLedgerSubjects.LoanProduct, _loanProduct)] = _gl["LOAN_PRINCIPAL"].Id
        };

        if (!withoutSavingsMapping)
        {
            controls[(BankingLedgerSubjects.SavingsProduct, _savingsProduct)] = _gl["MEMBER_SAVINGS"].Id;
        }

        return new OpeningBalanceLookups(
            new Dictionary<string, OpeningBalanceMember>(StringComparer.OrdinalIgnoreCase)
            {
                ["M01"] = new(Guid.CreateVersion7(), "Active"),
                ["M02"] = new(Guid.CreateVersion7(), "Active"),
                ["M03"] = new(Guid.CreateVersion7(), "Active")
            },
            new Dictionary<(OpeningBalanceRowKind, string), Guid>
            {
                [(OpeningBalanceRowKind.Savings, "SAV")] = _savingsProduct,
                [(OpeningBalanceRowKind.Deposit, "FD")] = _depositProduct,
                [(OpeningBalanceRowKind.Shares, "SHR")] = _shareProduct,
                [(OpeningBalanceRowKind.Loan, "LOAN")] = _loanProduct
            },
            _gl,
            controls);
    }

    private static OpeningBalanceGlAccount Gl(string code, string type) => new(Guid.CreateVersion7(), code, code, type, true);
}
