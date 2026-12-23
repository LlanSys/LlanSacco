namespace LS.Domain.Features.Banking.Reversals;

/// <summary>A transaction that a later, linked one can cancel. Neither is ever edited or removed.</summary>
public interface IReversibleTransaction
{
    /// <summary>Set once, when this transaction is cancelled. Its reference can then be used again.</summary>
    DateTimeOffset? ReversedAt { get; set; }

    /// <summary>The transaction this one cancels, or null when it is not a reversal.</summary>
    Guid? ReversalOfId { get; init; }
}
