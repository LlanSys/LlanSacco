using LS.Domain.Features.Banking.Reversals;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Deposits.Entities;

public class DepositTransaction : BaseEntity, IRetainedFinancialRecord, IReversibleTransaction
{
    public Guid DepositAccountId { get; set; }
    public DepositAccount Account { get; set; } = null!;

    public DepositTransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }

    public string? Reference { get; set; }

    /// <summary>The withdrawal a penalty was charged for, or that a returned penalty belongs to.</summary>
    public Guid? ParentTransactionId { get; init; }

    /// <summary>Interest the member gave up with this penalty.</summary>
    public decimal? InterestForfeited { get; init; }

    public DateTimeOffset? ReversedAt { get; set; }
    public Guid? ReversalOfId { get; init; }

    public static DepositTransaction Create(
        Guid depositAccountId,
        DepositTransactionType type,
        decimal amount,
        decimal balanceAfter,
        string? reference,
        string createdBy,
        Guid? parentTransactionId = null,
        decimal? interestForfeited = null)
    {
        return new DepositTransaction
        {
            Id = Guid.CreateVersion7(),
            DepositAccountId = depositAccountId,
            Type = type,
            Amount = amount,
            BalanceAfter = balanceAfter,
            Reference = reference,
            ParentTransactionId = parentTransactionId,
            InterestForfeited = interestForfeited,
            CreatedBy = createdBy,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public static DepositTransaction Reverse(
        DepositTransaction original, decimal balanceAfter, string createdBy, Guid? parentTransactionId = null)
    {
        ArgumentNullException.ThrowIfNull(original);
        return new DepositTransaction
        {
            DepositAccountId = original.DepositAccountId,
            Type = original.Type switch
            {
                DepositTransactionType.Deposit => DepositTransactionType.DepositReversal,
                DepositTransactionType.Withdrawal => DepositTransactionType.WithdrawalReversal,
                DepositTransactionType.Penalty => DepositTransactionType.PenaltyReversal,
                _ => throw new InvalidOperationException($"A {original.Type} is not reversed on its own.")
            },
            Amount = original.Amount,
            BalanceAfter = balanceAfter,
            Reference = original.Reference,
            ParentTransactionId = parentTransactionId,
            InterestForfeited = original.InterestForfeited,
            ReversalOfId = original.Id,
            CreatedBy = createdBy
        };
    }
}
