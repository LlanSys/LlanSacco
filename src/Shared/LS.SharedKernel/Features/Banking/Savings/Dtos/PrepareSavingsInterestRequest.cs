namespace LS.SharedKernel.Features.Banking.Savings.Dtos;

/// <summary>Rates are percentages: 8 means 8%.</summary>
public sealed record PrepareSavingsInterestRequest(Guid SavingsProductId, int Year, decimal Rate, decimal WithholdingTaxRate);
