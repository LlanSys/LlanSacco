namespace LS.SharedKernel.Features.Banking.Settings.Dtos;

/// <param name="InterestTaxRate">A percentage: 15 means 15%.</param>
public sealed record BankingSettingsDto(decimal InterestTaxRate, int FinancialYearEndMonth);
