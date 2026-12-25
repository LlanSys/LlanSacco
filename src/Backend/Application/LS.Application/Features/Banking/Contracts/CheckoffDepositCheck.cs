namespace LS.Application.Features.Banking.Contracts;

/// <summary>Whether deductions can be paid into savings and shares now. A problem is null when they can.</summary>
/// <param name="SharePrice">What one share costs, as only whole shares are sold.</param>
public sealed record CheckoffDepositCheck(string? SavingsProblem, string? SharesProblem, decimal SharePrice);
