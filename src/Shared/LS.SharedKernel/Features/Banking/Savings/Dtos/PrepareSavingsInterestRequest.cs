namespace LS.SharedKernel.Features.Banking.Savings.Dtos;

/// <summary>Rates are percentages: 8 means 8%. Without a tax rate, the one saved in the banking settings is used.</summary>
public sealed record PrepareSavingsInterestRequest(Guid SavingsProductId, int Year, decimal Rate, decimal? WithholdingTaxRate = null);
