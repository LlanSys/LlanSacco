namespace LS.SharedKernel.Features.Banking.Settings.Dtos;

/// <param name="InterestTaxRate">A percentage: 15 means 15%.</param>
/// <param name="DividendTaxRate">A percentage: 5 means 5%.</param>
public sealed record BankingSettingsDto(decimal InterestTaxRate, int FinancialYearEndMonth, decimal DividendTaxRate)
{
    public decimal NonResidentInterestTaxRate { get; init; } = 15m;
    public decimal NonResidentDividendTaxRate { get; init; } = 15m;
    public decimal ReserveTransferRate { get; init; } = 20m;
    public decimal MinimumCoreCapital { get; init; } = 10_000_000m;
    public decimal MinimumCoreToAssets { get; init; } = 10m;
    public decimal MinimumCoreToDeposits { get; init; } = 8m;
    public decimal MinimumInstitutionalToAssets { get; init; } = 8m;
    public decimal MinimumInstitutionalToCore { get; init; }
    public decimal CapitalDeductions { get; init; }
}
