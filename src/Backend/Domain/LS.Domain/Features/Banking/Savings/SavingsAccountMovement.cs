using LS.Domain.Features.Banking.Savings.Enums;

namespace LS.Domain.Features.Banking.Savings;

/// <summary>An account with one of its transactions; the transaction is empty for an account that has none.</summary>
public sealed record SavingsAccountMovement(
    Guid AccountId,
    Guid MemberId,
    decimal CurrentBalance,
    SavingsTransactionType? Type,
    decimal? Amount,
    DateTimeOffset? OccurredAt,
    string? Reference);
