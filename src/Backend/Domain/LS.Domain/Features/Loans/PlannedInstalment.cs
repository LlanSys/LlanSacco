namespace LS.Domain.Features.Loans;

/// <summary>An instalment that is not charged yet, as it will be if everything before it is paid on time.</summary>
public sealed record PlannedInstalment(int Number, DateTimeOffset DueDate, decimal Interest, decimal Principal);
