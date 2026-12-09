using LS.Domain.Features.Banking.Savings;
using LS.Domain.Shared.ValueObjects;
using LS.Domain.Features.Banking.Savings.Enums;

namespace LS.Tests.Unit.Features.Banking;

public sealed class SavingsInterestMathTests
{
    private static readonly Guid Account = Guid.CreateVersion7();

    // Worked examples from docs/architecture/reference-sacco-acceptance-pack.md, section 7.
    [Theory]
    [InlineData("2024-06-01", 200000, 2025, 8, 16000.00)] // unchanged all year
    [InlineData("2025-07-01", 100000, 2025, 8, 4032.88)] // 184 of 365 days
    [InlineData("2024-02-29", 100000, 2024, 10, 8387.98)] // 307 of 366 days
    public void Interest_follows_the_daily_closing_balance(string date, decimal amount, int year, decimal rate, decimal expected)
    {
        var due = Assert.Single(SavingsInterestMath.ForYear([Move(SavingsTransactionType.Deposit, amount, date + "T09:00:00Z")], new FinancialYear(year, 12), rate, _ => 0));
        Assert.Equal(expected, due.Interest);
    }

    [Fact]
    public void Withdrawn_money_stops_earning_and_later_years_are_ignored()
    {
        var due = Assert.Single(SavingsInterestMath.ForYear(
            [
                Move(SavingsTransactionType.Opening, 36500, "2024-01-01T09:00:00Z"),
                Move(SavingsTransactionType.Withdrawal, 36500, "2025-01-11T09:00:00Z"), // earned 1 to 10 January
                Move(SavingsTransactionType.Deposit, 99999, "2026-01-01T09:00:00Z")
            ],
            new FinancialYear(2025, 12),
            10,
            _ => 15));

        Assert.Equal(100m, due.Interest);
        Assert.Equal(15m, due.WithholdingTax);
        Assert.Equal(1000m, due.AverageBalance);
    }

    [Fact]
    public void Interest_already_credited_daily_is_deducted_and_does_not_earn()
    {
        var due = Assert.Single(SavingsInterestMath.ForYear(
            [
                Move(SavingsTransactionType.Deposit, 10000, "2024-01-01T09:00:00Z"),
                Move(SavingsTransactionType.Interest, 30, "2025-02-01T09:00:00Z", "INT:account:20250201")
            ],
            new FinancialYear(2025, 12),
            10,
            _ => 0));

        Assert.Equal(970m, due.Interest);
    }

    [Fact]
    public void A_year_ending_in_june_runs_from_july_and_is_named_after_its_last_year()
    {
        var year = new FinancialYear(2026, 6);
        Assert.Equal((new DateOnly(2025, 7, 1), new DateOnly(2026, 6, 30), 365), (year.Start, year.End, year.Days));
        Assert.Equal(year, FinancialYear.Containing(new DateOnly(2025, 7, 1), 6));
        Assert.Equal(year, FinancialYear.Containing(new DateOnly(2026, 6, 30), 6));
        Assert.Equal(new DateOnly(2027, 3, 1), new FinancialYear(2028, 2).Start);

        // 181 days from 1 January to 30 June; July's deposit belongs to the next year.
        var due = Assert.Single(SavingsInterestMath.ForYear(
            [
                Move(SavingsTransactionType.Deposit, 36500, "2026-01-01T09:00:00Z"),
                Move(SavingsTransactionType.Deposit, 99999, "2026-07-01T09:00:00Z")
            ],
            year,
            10,
            _ => 15));

        Assert.Equal(1810m, due.Interest);
    }

    [Fact]
    public void Days_end_at_midnight_in_kenya()
    {
        Assert.Equal(new DateOnly(2026, 1, 1), SavingsInterestMath.KenyaDate(DateTimeOffset.Parse("2025-12-31T21:00:00Z")));
        Assert.Equal(DateTimeOffset.Parse("2025-12-31T21:00:00Z"), SavingsInterestMath.EndOfDay(new DateOnly(2025, 12, 31)));
    }

    private static SavingsAccountMovement Move(SavingsTransactionType type, decimal amount, string at, string? reference = null) =>
        new(Account, Account, 0, type, amount, DateTimeOffset.Parse(at), reference);
}
