namespace LS.SharedKernel.Features.Loans.Reversals.Dtos;

/// <summary>Why a reversal is rejected or withdrawn.</summary>
public sealed record DecideLoanReversalRequest(string Reason);
