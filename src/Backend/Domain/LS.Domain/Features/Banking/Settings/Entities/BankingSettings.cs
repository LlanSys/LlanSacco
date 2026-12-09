using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Settings.Entities;

/// <summary>A SACCO's own banking rules. A SACCO that has saved none uses these defaults.</summary>
public class BankingSettings : BaseEntity
{
    /// <summary>Kenya's Income Tax Act, Third Schedule, taxes interest paid to resident individuals at 15%.</summary>
    public decimal InterestTaxRate { get; set; } = 15m;

    /// <summary>Kenya's Income Tax Act, Third Schedule, taxes dividends paid to residents at 5%.</summary>
    public decimal DividendTaxRate { get; set; } = 5m;

    /// <summary>The same schedule, paragraph 3(e), taxes interest paid to non-residents at 15%.</summary>
    public decimal NonResidentInterestTaxRate { get; set; } = 15m;

    /// <summary>The same schedule, paragraph 3(d), taxes dividends paid to non-residents at 15%.</summary>
    public decimal NonResidentDividendTaxRate { get; set; } = 15m;

    /// <summary>The part of each year's surplus moved to the statutory reserve, as a percentage.</summary>
    public decimal ReserveTransferRate { get; set; } = 20m;

    // The capital minimums start at those for deposit-taking SACCOs, which are the strictest. Zero turns one off.

    /// <summary>The least core capital allowed, in shillings.</summary>
    public decimal MinimumCoreCapital { get; set; } = 10_000_000m;

    /// <summary>Core capital as a percentage of total assets.</summary>
    public decimal MinimumCoreToAssets { get; set; } = 10m;

    /// <summary>Core capital as a percentage of members' deposits.</summary>
    public decimal MinimumCoreToDeposits { get; set; } = 8m;

    /// <summary>Institutional capital (core capital other than members' shares) as a percentage of total assets.</summary>
    public decimal MinimumInstitutionalToAssets { get; set; } = 8m;

    /// <summary>Institutional capital as a percentage of core capital. Non-deposit-taking SACCOs need 50%.</summary>
    public decimal MinimumInstitutionalToCore { get; set; }

    /// <summary>Equity that does not count as capital, such as revaluation gains and investments in other institutions.</summary>
    public decimal CapitalDeductions { get; set; }

    /// <summary>The month the financial year ends in, 1 to 12.</summary>
    public int FinancialYearEndMonth { get; set; } = 12;
}
