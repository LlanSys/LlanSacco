namespace LS.Domain.Features.Banking.Dividends;

/// <summary>One capital requirement. Amounts are in shillings, or percentages when <paramref name="IsPercentage"/>.</summary>
public sealed record CapitalCheck(string Name, decimal Actual, decimal Minimum, bool IsPercentage, bool IsMet);
