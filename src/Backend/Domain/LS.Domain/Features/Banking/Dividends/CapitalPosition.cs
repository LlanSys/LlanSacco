using LS.Domain.Features.Banking.Settings.Entities;

namespace LS.Domain.Features.Banking.Dividends;

/// <summary>
/// A SACCO's capital under the SACCO Societies regulations (deposit-taking 2010, regulation 9; non-deposit-taking 2020,
/// regulation 11).
/// </summary>
/// <param name="Core">Members' shares, reserves and retained earnings.</param>
/// <param name="ShareCapital">The part of core capital that is members' shares.</param>
public sealed record CapitalPosition(decimal Core, decimal ShareCapital, decimal Assets, decimal Deposits)
{
    private decimal Institutional => Core - ShareCapital;

    /// <summary>The regulator's return counts half of the current year's surplus, but all of a loss.</summary>
    public static decimal CountedResult(decimal currentResult) => currentResult > 0 ? currentResult / 2 : currentResult;

    /// <summary>The requirements the SACCO has switched on.</summary>
    public IReadOnlyList<CapitalCheck> Check(BankingSettings settings)
    {
        var checks = new List<CapitalCheck>();

        if (settings.MinimumCoreCapital > 0)
        {
            checks.Add(new("Core capital", Core, settings.MinimumCoreCapital, false, Core >= settings.MinimumCoreCapital));
        }

        Add("Core capital to total assets", Core, Assets, settings.MinimumCoreToAssets);
        Add("Core capital to deposits", Core, Deposits, settings.MinimumCoreToDeposits);
        Add("Institutional capital to total assets", Institutional, Assets, settings.MinimumInstitutionalToAssets);
        Add("Institutional capital to core capital", Institutional, Core, settings.MinimumInstitutionalToCore);
        return checks;

        // Whether it is met is decided on the exact amounts; the percentage is only for showing, rounded down.
        void Add(string name, decimal part, decimal whole, decimal minimum)
        {
            if (minimum > 0)
            {
                var percentage = whole > 0 ? Math.Floor(part * 10000m / whole) / 100m : 0;
                checks.Add(new(name, percentage, minimum, true, part >= whole * minimum / 100m && part >= 0));
            }
        }
    }
}
