using LS.Domain.Features.Banking.Shares;
using LS.Domain.Features.Banking.Shares.Enums;
using LS.Domain.Shared.ValueObjects;

namespace LS.Domain.Features.Banking.Dividends;

/// <summary>
/// A yearly dividend on the average of each day's closing share value, so shares held for part of a year earn for that part.
/// Days run from midnight to midnight in Kenya.
/// </summary>
public static class DividendMath
{
    /// <summary>Accounts whose transactions do not add up to their value, so their daily values cannot be trusted.</summary>
    public static int CountUnreconciled(IEnumerable<ShareAccountMovement> movements) =>
        movements.GroupBy(movement => movement.AccountId)
            .Count(account => account.Sum(Signed) != account.First().CurrentValue);

    public static IReadOnlyList<DividendDue> ForYear(
        IEnumerable<ShareAccountMovement> movements,
        FinancialYear year,
        decimal rate,
        Func<Guid, decimal> withholdingTaxRate)
    {
        var due = new List<DividendDue>();

        foreach (var member in movements.GroupBy(movement => movement.MemberId))
        {
            var valueDays = member.Sum(movement => Signed(movement) * DaysHeld(movement, year));
            var dividend = Round(valueDays * rate / 100m / year.Days);

            if (dividend > 0)
            {
                due.Add(new DividendDue(member.Key, Round(valueDays / year.Days), dividend, Round(dividend * withholdingTaxRate(member.Key) / 100m)));
            }
        }

        return due;
    }

    // A transaction counts in the closing value of its own day and of every later day in the year.
    private static int DaysHeld(ShareAccountMovement movement, FinancialYear year)
    {
        if (movement.OccurredAt is not { } occurredAt)
        {
            return 0;
        }

        var date = KenyaTime.DateOf(occurredAt);

        // As with savings, the cutover day belongs to the old system.
        if (movement.Type == ShareTransactionType.Opening)
        {
            date = date.AddDays(1);
        }

        return date > year.End ? 0 : date < year.Start ? year.Days : year.End.DayNumber - date.DayNumber + 1;
    }

    private static decimal Signed(ShareAccountMovement movement) =>
        movement.Type is ShareTransactionType.TransferOut or ShareTransactionType.PurchaseReversal
            ? -(movement.Amount ?? 0)
            : movement.Amount ?? 0;

    private static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.ToEven);
}
