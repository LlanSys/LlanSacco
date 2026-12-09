namespace LS.Domain.Features.Banking.Dividends;

/// <summary>What one member earned in a year.</summary>
public sealed record DividendDue(Guid MemberId, decimal AverageShares, decimal Dividend, decimal WithholdingTax);
