namespace LS.SharedKernel.Features.Loans.Reversals.Dtos;

/// <param name="Kind">The kind of transaction, as the transactions list gives it.</param>
public sealed record RequestLoanReversalRequest(Guid TransactionId, string Kind, string Reason);
