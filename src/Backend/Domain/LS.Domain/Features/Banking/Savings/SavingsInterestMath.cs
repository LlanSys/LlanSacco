using LS.Domain.Features.Banking.Savings.Enums;

namespace LS.Domain.Features.Banking.Savings;

/// <summary>
/// Yearly interest on the average of each day's closing balance. The whole balance earns, including money held as a loan
/// guarantee. Days run from midnight to midnight in Kenya.
/// </summary>
public static class SavingsInterestMath
{
    /// <summary>Reference prefix of the daily interest credited before interest became yearly.</summary>
    public const string DailyCreditPrefix = "INT:";

    private static readonly TimeSpan KenyaOffset = TimeSpan.FromHours(3);

    /// <summary>The transaction types that lower a balance; all others raise it.</summary>
    public static IReadOnlyList<SavingsTransactionType> Reductions { get; } =
    [
        SavingsTransactionType.Withdrawal,
        SavingsTransactionType.Fee,
        SavingsTransactionType.GuarantorRecovery,
        SavingsTransactionType.WithholdingTax
    ];

    public static DateOnly KenyaDate(DateTimeOffset moment) => DateOnly.FromDateTime(moment.ToOffset(KenyaOffset).DateTime);

    /// <summary>The first moment after <paramref name="date"/> ends in Kenya, in UTC.</summary>
    public static DateTimeOffset EndOfDay(DateOnly date) =>
        new DateTimeOffset(date.AddDays(1).ToDateTime(TimeOnly.MinValue), KenyaOffset).ToUniversalTime();

    public static decimal Daily(decimal closingBalance, decimal rate, int year) => Round(closingBalance * rate / 100m / DaysInYear(year));

    /// <summary>Accounts whose transactions do not add up to their balance, so their daily balances cannot be trusted.</summary>
    public static int CountUnreconciled(IEnumerable<SavingsAccountMovement> movements) =>
        movements.GroupBy(movement => movement.AccountId)
            .Count(account => account.Sum(Signed) != account.First().CurrentBalance);

    public static IReadOnlyList<SavingsInterestDue> ForYear(
        IEnumerable<SavingsAccountMovement> movements,
        int year,
        decimal rate,
        decimal withholdingTaxRate)
    {
        var days = DaysInYear(year);
        var due = new List<SavingsInterestDue>();

        foreach (var account in movements.GroupBy(movement => movement.AccountId))
        {
            decimal balanceDays = 0;
            decimal alreadyCredited = 0;

            foreach (var movement in account)
            {
                if (movement.OccurredAt is not { } occurredAt)
                {
                    continue;
                }

                var date = KenyaDate(occurredAt);

                if (date.Year > year)
                {
                    continue;
                }

                // Interest already credited for this year is part of the year's interest, not of the balance that earns it.
                if (date.Year == year && movement.Type == SavingsTransactionType.Interest
                    && movement.Reference?.StartsWith(DailyCreditPrefix, StringComparison.Ordinal) == true)
                {
                    alreadyCredited += movement.Amount ?? 0;
                    continue;
                }

                // A transaction counts in the closing balance of its own day and of every later day in the year.
                var daysHeld = date.Year < year ? days : days - date.DayOfYear + 1;
                balanceDays += Signed(movement) * daysHeld;
            }

            var interest = Math.Max(0, Round(balanceDays * rate / 100m / days) - alreadyCredited);

            if (interest > 0)
            {
                due.Add(new SavingsInterestDue(
                    account.Key,
                    account.First().MemberId,
                    Round(balanceDays / days),
                    interest,
                    Round(interest * withholdingTaxRate / 100m)));
            }
        }

        return due;
    }

    private static int DaysInYear(int year) => DateTime.IsLeapYear(year) ? 366 : 365;

    private static decimal Signed(SavingsAccountMovement movement)
    {
        var amount = movement.Amount ?? 0;
        return movement.Type is { } type && Reductions.Contains(type) ? -amount : amount;
    }

    private static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.ToEven);
}
