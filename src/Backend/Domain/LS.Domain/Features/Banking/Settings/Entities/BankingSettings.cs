using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Settings.Entities;

/// <summary>A SACCO's own banking rules. A SACCO that has saved none uses these defaults.</summary>
public class BankingSettings : BaseEntity
{
    /// <summary>Kenya's Income Tax Act, Third Schedule, taxes interest paid to resident individuals at 15%.</summary>
    public decimal InterestTaxRate { get; set; } = 15m;

    /// <summary>Kenya's Income Tax Act, Third Schedule, taxes dividends paid to residents at 5%.</summary>
    public decimal DividendTaxRate { get; set; } = 5m;

    /// <summary>The month the financial year ends in, 1 to 12.</summary>
    public int FinancialYearEndMonth { get; set; } = 12;
}
