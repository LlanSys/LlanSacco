using LS.Domain.Features.Banking.Dividends;
using LS.Domain.Features.Banking.Settings.Entities;

namespace LS.Tests.Unit.Features.Banking;

public sealed class CapitalPositionTests
{
    // Deposit-taking minimums: 10 million, 10% of assets, 8% of deposits, and institutional capital of 8% of assets.
    [Theory]
    [InlineData(12, 2, 120, 100, "")]
    [InlineData(9, 1, 50, 50, "Core capital")]
    [InlineData(12, 2, 121, 100, "Core capital to total assets")]
    [InlineData(12, 2, 120, 151, "Core capital to deposits")]
    [InlineData(12, 3, 120, 100, "Institutional capital to total assets")]
    [InlineData(-1, 0, 0, 0, "Core capital,Core capital to total assets,Core capital to deposits,Institutional capital to total assets")]
    public void Each_minimum_is_checked(decimal core, decimal shares, decimal assets, decimal deposits, string unmet)
    {
        const decimal Million = 1_000_000;
        var checks = new CapitalPosition(core * Million, shares * Million, assets * Million, deposits * Million).Check(NewSettings());
        Assert.Equal(4, checks.Count);
        Assert.Equal(unmet, string.Join(',', checks.Where(check => !check.IsMet).Select(check => check.Name)));
    }

    [Fact]
    public void Non_deposit_taking_minimums_replace_them()
    {
        var settings = NewSettings();
        settings.MinimumCoreCapital = 0;
        settings.MinimumInstitutionalToAssets = 0;
        settings.MinimumInstitutionalToCore = 50;

        var checks = new CapitalPosition(100, 50.01m, 1000, 1000).Check(settings);
        Assert.Equal(3, checks.Count);
        var unmet = Assert.Single(checks, check => !check.IsMet);
        Assert.Equal(("Institutional capital to core capital", 49.99m, 50m), (unmet.Name, unmet.Actual, unmet.Minimum));
    }

    [Fact]
    public void Half_of_this_years_surplus_counts_but_all_of_a_loss()
    {
        Assert.Equal(50m, CapitalPosition.CountedResult(100));
        Assert.Equal(-100m, CapitalPosition.CountedResult(-100));
    }

    private static BankingSettings NewSettings() => new() { CreatedBy = "test" };
}
