using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.CheckOff.Entities;

/// <summary>
/// A request to reverse posted lines of a batch, or one payment from an employer. Someone other than the person who asked,
/// and other than those who recorded what it reverses, decides it.
/// </summary>
public sealed class CheckoffReversal : BaseEntity, IRetainedFinancialRecord
{
    public Guid EmployerId { get; init; }

    /// <summary>The batch whose lines are reversed, or null for a payment.</summary>
    public Guid? CheckoffBatchId { get; init; }

    /// <summary>The payment that is reversed, or null for lines.</summary>
    public Guid? EmployerPaymentId { get; init; }

    public decimal Amount { get; init; }
    public required string Reason { get; init; }

    public CheckoffReversalStatus Status { get; private set; } = CheckoffReversalStatus.Pending;
    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Why the request was rejected or withdrawn.</summary>
    public string? DecisionReason { get; private set; }

    /// <summary>When the lines were last sent to be reversed.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public ICollection<CheckoffReversalLine> Lines { get; } = [];

    public bool IsRequestedBy(string actor) => string.Equals(CreatedBy, actor, StringComparison.OrdinalIgnoreCase);

    public void Approve(string actor, DateTimeOffset at)
    {
        Decide(CheckoffReversalStatus.Reversing, actor, at, null);
        StartedAt = at;
    }

    public void Reject(string actor, DateTimeOffset at, string reason) => Decide(CheckoffReversalStatus.Rejected, actor, at, reason);

    public void Withdraw(string actor, DateTimeOffset at, string reason) => Decide(CheckoffReversalStatus.Withdrawn, actor, at, reason);

    /// <summary>Tries what is left once more, after it stopped or was refused partway.</summary>
    public void Restart(DateTimeOffset at)
    {
        if (Status is not (CheckoffReversalStatus.Reversing or CheckoffReversalStatus.Completed))
        {
            throw new InvalidOperationException("Only an approved reversal can be tried again.");
        }

        Status = CheckoffReversalStatus.Reversing;
        StartedAt = at;
        CompletedAt = null;
    }

    public void Complete(DateTimeOffset at)
    {
        if (Status != CheckoffReversalStatus.Reversing)
        {
            throw new InvalidOperationException("Only an approved reversal can be completed.");
        }

        Status = CheckoffReversalStatus.Completed;
        CompletedAt = at;
    }

    private void Decide(CheckoffReversalStatus outcome, string actor, DateTimeOffset at, string? reason)
    {
        if (Status != CheckoffReversalStatus.Pending)
        {
            throw new InvalidOperationException("The request has already been decided.");
        }

        Status = outcome;
        DecidedBy = actor;
        DecidedAt = at;
        DecisionReason = reason;
    }
}
