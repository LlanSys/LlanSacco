using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Deposits.Entities;

public class DepositAccount : BaseEntity
{
    public Guid MemberId { get; set; }

    public Guid DepositProductId { get; set; }
    public DepositProduct Product { get; set; } = null!;

    public decimal Balance { get; set; }
    public DateOnly? LastInterestAccruedOn { get; set; }
    public decimal AccruedInterest { get; set; }

    /// <summary>How much of <see cref="AccruedInterest"/> the ledger already shows as owed to the member, in whole cents.</summary>
    public decimal InterestInLedger { get; set; }

    public DateTimeOffset MaturityDate { get; set; }
    public bool IsActive { get; set; } = true;

    public static DepositAccount Create(Guid memberId, Guid depositProductId, DateTimeOffset maturityDate, string createdBy)
    {
        return new DepositAccount
        {
            Id = Guid.CreateVersion7(),
            MemberId = memberId,
            DepositProductId = depositProductId,
            Balance = 0,
            AccruedInterest = 0,
            MaturityDate = maturityDate,
            IsActive = true,
            CreatedBy = createdBy,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    /// <summary>
    /// Adds simple daily interest on the current balance up to and including <paramref name="through"/>, covering missed days.
    /// The maturity day itself earns nothing. Call it before changing the balance.
    /// </summary>
    public void AccrueInterest(decimal annualRate, DateOnly through)
    {
        var lastEarningDay = DateOnly.FromDateTime(MaturityDate.UtcDateTime).AddDays(-1);
        var end = through < lastEarningDay ? through : lastEarningDay;
        var days = end.DayNumber - (LastInterestAccruedOn ?? end.AddDays(-1)).DayNumber;

        if (days <= 0)
        {
            return;
        }

        AccruedInterest += Math.Round(Balance * (annualRate / 100m) * days / 365m, 4);
        LastInterestAccruedOn = end;
    }

    /// <summary>
    /// The interest <paramref name="amount"/> earned, or would have earned, from <paramref name="firstDay"/> to the last day
    /// already accrued.
    /// </summary>
    public decimal InterestOn(decimal amount, decimal annualRate, DateOnly firstDay)
    {
        var days = LastInterestAccruedOn is { } last ? last.DayNumber - firstDay.DayNumber + 1 : 0;
        return days <= 0 ? 0 : Math.Round(amount * (annualRate / 100m) * days / 365m, 4);
    }

    /// <summary>Brings the ledger's share of the interest up to date and returns the change to post; negative when interest was forfeited.</summary>
    public decimal TakeUnpostedInterest()
    {
        var owed = Math.Round(AccruedInterest, 2);
        var change = owed - InterestInLedger;
        InterestInLedger = owed;
        return change;
    }
}
