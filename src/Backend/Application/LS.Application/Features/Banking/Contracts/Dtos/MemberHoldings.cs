namespace LS.Application.Features.Banking.Contracts.Dtos;

/// <summary>A member's total savings balance and total share value.</summary>
public sealed record MemberHoldings(decimal TotalSavings, decimal TotalShares);
