namespace LS.Domain.Features.Banking.Savings;

/// <summary>What one account earned in a year.</summary>
public sealed record SavingsInterestDue(Guid AccountId, Guid MemberId, decimal AverageBalance, decimal Interest, decimal WithholdingTax);
