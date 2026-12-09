namespace LS.SharedKernel.Features.Banking.Settings.Dtos;

/// <param name="InterestTaxRate">A percentage: 15 means 15%.</param>
/// <param name="DividendTaxRate">A percentage: 5 means 5%.</param>
public sealed record BankingSettingsDto(decimal InterestTaxRate, int FinancialYearEndMonth, decimal DividendTaxRate);
