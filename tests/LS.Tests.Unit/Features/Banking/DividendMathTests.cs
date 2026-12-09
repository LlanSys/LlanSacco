using LS.Domain.Features.Banking.Dividends;
using LS.Domain.Features.Banking.Shares;
using LS.Domain.Features.Banking.Shares.Enums;
using LS.Domain.Shared.ValueObjects;

namespace LS.Tests.Unit.Features.Banking;

public sealed class DividendMathTests
{
    private static readonly Guid Account = Guid.CreateVersion7();
    private static readonly Guid Member = Guid.CreateVersion7();

    // Worked examples from docs/architecture/reference-sacco-acceptance-pack.md, section 7.
    [Theory]
    [InlineData("2024-06-01", 100000, 2025, 10000.00)] // unchanged all year
    [InlineData("2024-02-29", 100000, 2024, 8387.98)] // 307 of 366 days
    public void Dividend_follows_the_daily_closing_value(string date, decimal amount, int year, decimal expected)
    {
        var due = Assert.Single(Due(year, Move(ShareTransactionType.Purchase, amount, date)));
        Assert.Equal(expected, due.Dividend);
    }

    [Fact]
    public void Shares_bought_during_the_year_earn_from_that_day()
    {
        var due = Assert.Single(Due(
            2025,
            Move(ShareTransactionType.Purchase, 50000, "2024-06-01"),
            Move(ShareTransactionType.Purchase, 50000, "2025-07-01")));

        Assert.Equal(7520.55m, due.Dividend);
        Assert.Equal(376.03m, due.WithholdingTax);
        Assert.Equal(75205.48m, due.AverageShares);
    }

    [Fact]
    public void Transferred_shares_stop_earning_and_later_years_are_ignored()
    {
        var due = Assert.Single(Due(
            2025,
            Move(ShareTransactionType.Opening, 36500, "2023-12-31"),
            Move(ShareTransactionType.TransferOut, 36500, "2025-01-11"), // earned 1 to 10 January
            Move(ShareTransactionType.TransferIn, 99999, "2026-01-01")));

        Assert.Equal(100m, due.Dividend);
    }

    [Fact]
    public void An_opening_holding_earns_from_the_day_after_cutover()
    {
        Assert.Equal(10m, Assert.Single(Due(2025, Move(ShareTransactionType.Opening, 36500, "2025-12-30"))).Dividend);
        Assert.Empty(Due(2025, Move(ShareTransactionType.Opening, 36500, "2025-12-31")));
    }

    [Fact]
    public void Several_accounts_of_a_member_are_one_dividend()
    {
        var movements = new[]
        {
            Move(ShareTransactionType.Purchase, 1000, "2024-06-01"),
            Move(ShareTransactionType.Purchase, 500, "2024-06-01") with { AccountId = Guid.CreateVersion7() }
        };

        Assert.Equal(150m, Assert.Single(Due(2025, movements)).Dividend);
    }

    [Fact]
    public void Accounts_that_do_not_add_up_are_counted()
    {
        var bought = Move(ShareTransactionType.Purchase, 1000, "2024-06-01");
        Assert.Equal(0, DividendMath.CountUnreconciled([bought with { CurrentValue = 700 }, Move(ShareTransactionType.TransferOut, 300, "2024-07-01") with { CurrentValue = 700 }]));
        Assert.Equal(1, DividendMath.CountUnreconciled([bought with { CurrentValue = 900 }]));
        Assert.Equal(1, DividendMath.CountUnreconciled([new(Account, Member, 100, null, null, null)]));
    }

    [Fact]
    public void Each_member_is_taxed_at_their_own_rate()
    {
        var abroad = Guid.CreateVersion7();
        var due = DividendMath.ForYear(
            [
                Move(ShareTransactionType.Purchase, 1000, "2024-06-01"),
                Move(ShareTransactionType.Purchase, 1000, "2024-06-01") with { MemberId = abroad }
            ],
            new FinancialYear(2025, 12),
            10,
            member => member == abroad ? 15 : 5);

        Assert.Equal([5m, 15m], due.Select(d => d.WithholdingTax));
    }

    private static IReadOnlyList<DividendDue> Due(int year, params ShareAccountMovement[] movements) =>
        DividendMath.ForYear(movements, new FinancialYear(year, 12), 10, _ => 5);

    private static ShareAccountMovement Move(ShareTransactionType type, decimal amount, string date) =>
        new(Account, Member, 0, type, amount, DateTimeOffset.Parse(date + "T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
}
