namespace LS.SharedKernel.Features.Banking.Reversals.Dtos;

/// <summary>Why a reversal is rejected or withdrawn.</summary>
public sealed record DecideBankingReversalRequest(string Reason);
