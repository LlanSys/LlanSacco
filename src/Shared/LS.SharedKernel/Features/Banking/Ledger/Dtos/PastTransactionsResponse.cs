namespace LS.SharedKernel.Features.Banking.Ledger.Dtos;

/// <summary>Transactions of one kind that the ledger does not have.</summary>
public sealed record PastTransactionsResponse(string Kind, int Count, decimal Amount, DateTimeOffset Oldest, DateTimeOffset Newest);
