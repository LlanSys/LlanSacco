using LS.Domain.Features.Banking.Reversals.Enums;

namespace LS.Domain.Features.Banking.Reversals;

/// <summary>One transaction from any Banking table.</summary>
public sealed class BankingTransactionRow
{
    public Guid Id { get; init; }
    public BankingTransactionKind Kind { get; init; }
    public Guid? MemberId { get; init; }

    /// <summary>The product, till or vault it belongs to.</summary>
    public string? Account { get; init; }

    public decimal Amount { get; init; }
    public string? Reference { get; init; }
    public DateTimeOffset RecordedAt { get; init; }
    public required string PostedBy { get; init; }
    public DateTimeOffset? ReversedAt { get; init; }
}
