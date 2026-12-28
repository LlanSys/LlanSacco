namespace LS.Application.Features.Accounting.Contracts;

/// <summary>One payment checkoff made, and whether it can be reversed.</summary>
/// <param name="Problem">Why it cannot be reversed now, or null when it can or no longer needs to be.</param>
public sealed record CheckoffPaymentCheck(decimal Amount, CheckoffPaymentState State, string? Problem = null);
