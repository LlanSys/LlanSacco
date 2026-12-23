namespace LS.SharedKernel.Features.Banking.Reversals.Dtos;

/// <param name="TellerTillId">For cash at the counter, the open till it goes through; the original's till when empty.</param>
public sealed record ApproveBankingReversalRequest(Guid? TellerTillId);
