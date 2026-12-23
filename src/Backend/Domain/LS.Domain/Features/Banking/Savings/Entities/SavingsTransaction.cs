using LS.Domain.Features.Banking.Reversals;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Savings.Entities;

public class SavingsTransaction : BaseEntity, IRetainedFinancialRecord, IReversibleTransaction
{
    public Guid SavingsAccountId { get; set; }

    public SavingsTransactionType Type { get; set; }

    public decimal Amount { get; set; }

    /// <summary>When the money counts for interest, if that is not when the transaction was recorded.</summary>
    public DateTimeOffset? EffectiveAt { get; set; }

    public string? Notes { get; set; }

    public string? ExternalReferenceId { get; set; }
    public Guid? GuarantorOperationId { get; set; }
    public Guid? GuarantorPledgeId { get; set; }

    /// <summary>The withdrawal a fee was charged for, or that a returned fee belongs to.</summary>
    public Guid? ParentTransactionId { get; init; }

    public DateTimeOffset? ReversedAt { get; set; }
    public Guid? ReversalOfId { get; init; }

    public static SavingsTransaction Create(
        Guid savingsAccountId,
        SavingsTransactionType type,
        decimal amount,
        string? notes,
        string? externalReferenceId,
        string createdBy,
        Guid? parentTransactionId = null)
    {
        return new SavingsTransaction
        {
            Id = Guid.CreateVersion7(),
            SavingsAccountId = savingsAccountId,
            Type = type,
            Amount = amount,
            Notes = notes,
            ExternalReferenceId = externalReferenceId,
            ParentTransactionId = parentTransactionId,
            CreatedBy = createdBy,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    /// <summary>
    /// Cancels <paramref name="original"/>. It counts for interest from <paramref name="effectiveAt"/>, normally when the
    /// original did, so that together they earn nothing.
    /// </summary>
    public static SavingsTransaction Reverse(
        SavingsTransaction original, DateTimeOffset effectiveAt, string notes, string createdBy, Guid? parentTransactionId = null)
    {
        ArgumentNullException.ThrowIfNull(original);
        return new SavingsTransaction
        {
            SavingsAccountId = original.SavingsAccountId,
            Type = original.Type switch
            {
                SavingsTransactionType.Deposit => SavingsTransactionType.DepositReversal,
                SavingsTransactionType.Withdrawal => SavingsTransactionType.WithdrawalReversal,
                SavingsTransactionType.Fee => SavingsTransactionType.FeeReversal,
                SavingsTransactionType.GuarantorRecovery => SavingsTransactionType.GuarantorRecoveryReversal,
                _ => throw new InvalidOperationException($"A {original.Type} is not reversed on its own.")
            },
            Amount = original.Amount,
            EffectiveAt = effectiveAt,
            Notes = notes,
            ParentTransactionId = parentTransactionId,
            ReversalOfId = original.Id,
            CreatedBy = createdBy
        };
    }
}
