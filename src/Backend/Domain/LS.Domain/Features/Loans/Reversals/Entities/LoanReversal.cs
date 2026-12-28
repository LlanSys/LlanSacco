using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Loans.Reversals.Entities;

/// <summary>
/// A request to cancel one loan transaction. Someone other than the person who asked, and other than the person who
/// recorded the transaction, decides it. A transaction has at most one request that is live: undecided, at Banking or done.
/// </summary>
public sealed class LoanReversal : BaseEntity, IRetainedFinancialRecord
{
    public LoanTransactionKind Kind { get; init; }
    public Guid LoanId { get; init; }

    /// <summary>The repayment, or the loan for a disbursement.</summary>
    public Guid TransactionId { get; init; }

    /// <summary>The reference of the transaction's journal in the ledger. Each disbursement of a loan has its own.</summary>
    public required string JournalReference { get; init; }

    public Guid MemberId { get; init; }
    public decimal Amount { get; init; }
    public DateTimeOffset TransactionAt { get; init; }

    /// <summary>Who recorded the transaction. They cannot decide its reversal.</summary>
    public required string PostedBy { get; init; }

    public required string Reason { get; init; }

    /// <summary>Who asked for it in CheckOff, when it was asked for and approved there. Otherwise whoever recorded this asked.</summary>
    public string? RequestedInCheckoffBy { get; init; }

    public LoanReversalStatus Status { get; private set; } = LoanReversalStatus.Pending;
    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Why the request was rejected, withdrawn or refused by Banking.</summary>
    public string? DecisionReason { get; private set; }

    /// <summary>When the balances changed.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>How much of the guarantees could not be held again, because guarantors had used the money.</summary>
    public decimal GuaranteeShortfall { get; private set; }

    public string RequestedBy => RequestedInCheckoffBy ?? CreatedBy;

    public bool IsRequestedBy(string actor) => string.Equals(RequestedBy, actor, StringComparison.OrdinalIgnoreCase);

    public bool WasPostedBy(string actor) => string.Equals(PostedBy, actor, StringComparison.OrdinalIgnoreCase);

    public void Reject(string actor, DateTimeOffset at, string reason) => Decide(LoanReversalStatus.Rejected, actor, at, reason);

    public void Withdraw(string actor, DateTimeOffset at, string reason) => Decide(LoanReversalStatus.Withdrawn, actor, at, reason);

    /// <summary>Approves it. It is done once <see cref="Complete"/> is called, at once or when Banking confirms.</summary>
    public void Approve(string actor, DateTimeOffset at) => Decide(LoanReversalStatus.WaitingForBanking, actor, at, null);

    public void Complete(DateTimeOffset at, decimal guaranteeShortfall)
    {
        LeaveBanking(LoanReversalStatus.Approved, at);
        CompletedAt = at;
        GuaranteeShortfall = guaranteeShortfall;
    }

    /// <summary>Banking could not do its part, so nothing changed.</summary>
    public void Refuse(DateTimeOffset at, string reason)
    {
        LeaveBanking(LoanReversalStatus.Refused, at);
        DecisionReason = reason;
    }

    private void Decide(LoanReversalStatus outcome, string actor, DateTimeOffset at, string? reason)
    {
        if (Status != LoanReversalStatus.Pending)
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

    private void LeaveBanking(LoanReversalStatus outcome, DateTimeOffset at)
    {
        if (Status != LoanReversalStatus.WaitingForBanking)
        {
            throw new InvalidOperationException("Only an approved reversal can be completed or refused.");
        }

        Status = outcome;
        UpdatedAt = at;
    }
}
