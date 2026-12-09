using LS.Domain.Features.Banking.Shares.Enums;

namespace LS.Domain.Features.Banking.Shares;

/// <summary>An account with one of its transactions; the transaction is empty for an account that has none.</summary>
public sealed record ShareAccountMovement(
    Guid AccountId,
    Guid MemberId,
    decimal CurrentValue,
    ShareTransactionType? Type,
    decimal? Amount,
    DateTimeOffset? OccurredAt);
