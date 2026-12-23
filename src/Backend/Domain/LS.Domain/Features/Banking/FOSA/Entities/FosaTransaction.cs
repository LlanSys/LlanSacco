using LS.Domain.Features.Banking.Reversals;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.FOSA.Entities;

public class FosaTransaction : BaseEntity, IRetainedFinancialRecord, IReversibleTransaction
{
    public Guid? FosaAccountId { get; set; }
    public FosaAccount? FosaAccount { get; set; }

    public Guid? TellerTillId { get; set; }
    public TellerTill? TellerTill { get; set; }

    public OtcTransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reference { get; set; } = null!;

    public DateTimeOffset? ReversedAt { get; set; }
    public Guid? ReversalOfId { get; init; }

    /// <summary>Cancels <paramref name="original"/> through a till that is open now, which need not be the original's.</summary>
    public static FosaTransaction Reverse(FosaTransaction original, Guid tellerTillId, string reference, string createdBy)
    {
        ArgumentNullException.ThrowIfNull(original);
        return new FosaTransaction
        {
            FosaAccountId = original.FosaAccountId,
            TellerTillId = tellerTillId,
            Type = original.Type switch
            {
                OtcTransactionType.CashDeposit => OtcTransactionType.CashDepositReversal,
                OtcTransactionType.CashWithdrawal => OtcTransactionType.CashWithdrawalReversal,
                _ => throw new InvalidOperationException("A reversal cannot be reversed.")
            },
            Amount = original.Amount,
            Reference = reference,
            ReversalOfId = original.Id,
            CreatedBy = createdBy
        };
    }

    public static FosaTransaction Create(Guid? fosaAccountId, Guid? tellerTillId, OtcTransactionType type, decimal amount, string reference, string createdBy)
    {
        return new FosaTransaction
        {
            FosaAccountId = fosaAccountId,
            TellerTillId = tellerTillId,
            Type = type,
            Amount = amount,
            Reference = reference,
            CreatedBy = createdBy
        };
    }
}
