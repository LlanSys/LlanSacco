namespace LS.SharedKernel.Features.Banking.Dividends.Dtos;

/// <param name="SavingsProductId">The savings product the dividend is paid into.</param>
/// <param name="Rate">A percentage: 10 means 10%.</param>
public sealed record PrepareDividendRequest(Guid SavingsProductId, int Year, decimal Rate);
