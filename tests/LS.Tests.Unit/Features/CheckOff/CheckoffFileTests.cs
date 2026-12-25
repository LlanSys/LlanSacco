using LS.SharedKernel.Features.CheckOff;

namespace LS.Tests.Unit.Features.CheckOff;

public class CheckoffFileTests
{
    [Fact]
    public void Reads_columns_in_any_order_and_joins_the_loans_of_a_member()
    {
        var file = CheckoffFile.Parse("""
            Loan Number,Payroll Number,NAME,savings,Shares,Loans
            LN-1,E1,"Demo, Wanjiru","1,000.50",200,300

            LN-2,E1,,,,400
            ,E2,Otieno Demo,50,,
            """);

        Assert.Empty(file.Errors);
        Assert.Equal(2, file.Rows.Count);
        var first = file.Rows[0];
        Assert.Equal(("E1", "Demo, Wanjiru", 1900.50m, 1000.50m, 200m), (first.PayrollNumber, first.MemberName, first.Total, first.Savings, first.Shares));
        Assert.Equal([("LN-1", 300m), ("LN-2", 400m)], first.Loans!.Select(loan => (loan.LoanNumber, loan.Amount)));
        Assert.Equal(("E2", 50m), (file.Rows[1].PayrollNumber, file.Rows[1].Total));
    }

    [Fact]
    public void A_line_with_only_a_total_has_no_split()
    {
        var row = Assert.Single(CheckoffFile.Parse("\uFEFFPayroll Number;Name;Total\r\nE1;Wanjiru Demo;1500\r\n").Rows);

        Assert.Equal(1500m, row.Total);
        Assert.False(row.HasSplit);
    }

    [Theory]
    [InlineData("E1,,100,,,,\nE1,,200,,,,")] // two totals
    [InlineData("E1,,,100,,,\nE1,,,200,,,")] // two savings amounts
    [InlineData("E1,,,,,100,LN-1\nE1,,,,,100,LN-1")] // the same loan twice
    [InlineData("E1,,100,,,,\nE1,,,,,100,LN-1")] // a loan after a line that is split by the instruction
    public void A_payroll_number_repeated_for_anything_but_another_loan_stays_for_validation_to_reject(string lines) =>
        Assert.Equal(2, CheckoffFile.Parse($"{CheckoffFile.Template}\n{lines}").Rows.Count);

    [Theory]
    [InlineData("", "The file is empty.")]
    [InlineData("E1,Wanjiru Demo,100", "is not known")]
    [InlineData("Name,Total\nWanjiru Demo,100", "column headings")]
    [InlineData("Payroll Number,Total,Total\nE1,1,1", "same heading")]
    [InlineData("Payroll Number,Total\nE1,\"100", "never closed")]
    [InlineData("Payroll Number,Total", "no deductions")]
    [InlineData("Payroll Number,Total\n,100", "Line 2: The payroll number is missing.")]
    [InlineData("Payroll Number,Total\nE1,ten", "Line 2: \"ten\" is not an amount.")]
    [InlineData("Payroll Number,Total\nE1,-5", "is not an amount")]
    [InlineData("Payroll Number,Total\nE1,1.005", "is not an amount")]
    [InlineData("Payroll Number,Total\nE1,", "There is no amount.")]
    [InlineData("Payroll Number,Total\nE1,1\n\n\"E\n2\",", "Line 4:")]
    [InlineData("Payroll Number,Loans\nE1,10", "has no loan number")]
    [InlineData("Payroll Number,Savings,Loan Number\nE1,10,LN-1", "has no loan amount")]
    [InlineData("Payroll Number,Total,Savings\nE1,100,90", "do not add up")]
    public void Says_what_is_wrong_and_returns_no_rows(string content, string expected)
    {
        var file = CheckoffFile.Parse(content);

        Assert.Empty(file.Rows);
        Assert.Contains(expected, Assert.Single(file.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_more_members_than_a_batch_can_hold()
    {
        var lines = Enumerable.Range(0, CheckoffFile.MaxRows + 1).Select(number => $"E{number},1");

        Assert.Contains("5,001 members", Assert.Single(CheckoffFile.Parse("Payroll Number,Total\n" + string.Join('\n', lines)).Errors), StringComparison.Ordinal);
    }
}
