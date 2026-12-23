using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Reversals.Entities;

/// <summary>
/// A request to cancel one Banking transaction. Someone other than the person who asked, and other than the person who
/// recorded the transaction, decides it. A transaction has at most one request that is pending or approved.
/// </summary>
public sealed class BankingReversal : BaseEntity, IRetainedFinancialRecord
{
    public BankingTransactionKind Kind { get; init; }
    public Guid TransactionId { get; init; }

    /// <summary>The reference of the transaction's journal in the ledger.</summary>
    public required string JournalReference { get; init; }

    public Guid? MemberId { get; init; }
    public decimal Amount { get; init; }
    public DateTimeOffset TransactionAt { get; init; }

    /// <summary>Who recorded the transaction. They cannot decide its reversal.</summary>
    public required string PostedBy { get; init; }

    /// <summary>The till the cash first went through, for a transaction at the counter.</summary>
    public Guid? TellerTillId { get; init; }

    public required string Reason { get; init; }

    public BankingReversalStatus Status { get; private set; } = BankingReversalStatus.Pending;
    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Why the request was rejected or withdrawn.</summary>
    public string? DecisionReason { get; private set; }

    public bool IsRequestedBy(string actor) => string.Equals(CreatedBy, actor, StringComparison.OrdinalIgnoreCase);

    public bool WasPostedBy(string actor) => string.Equals(PostedBy, actor, StringComparison.OrdinalIgnoreCase);

    public void Decide(BankingReversalStatus outcome, string actor, DateTimeOffset at, string? reason = null)
    {
        if (outcome == BankingReversalStatus.Pending)
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A decision approves, rejects or withdraws a request.");
        }

        if (Status != BankingReversalStatus.Pending)
        {
            throw new InvalidOperationException("The request has already been decided.");
        }

        Status = outcome;
        DecidedBy = actor;
        DecidedAt = at;
        DecisionReason = reason;
        UpdatedAt = at;
        UpdatedBy = actor;
    }
}
