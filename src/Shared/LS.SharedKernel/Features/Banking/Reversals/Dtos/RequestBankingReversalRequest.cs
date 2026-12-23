namespace LS.SharedKernel.Features.Banking.Reversals.Dtos;

/// <param name="Kind">The kind of transaction, as the transactions list gives it.</param>
public sealed record RequestBankingReversalRequest(Guid TransactionId, string Kind, string Reason);
