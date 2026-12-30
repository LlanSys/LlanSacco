using LS.Domain.Shared.ValueObjects;

namespace LS.Domain.Features.Loans;

/// <summary>Monthly due dates, in Kenya time. A loan paid out on the last day of a month falls due on the last day of each month.</summary>
public static class InstalmentDates
{
    /// <param name="months">How many months after <paramref name="start"/>.</param>
    public static DateTimeOffset After(DateTimeOffset start, int months)
    {
        var local = start.ToOffset(KenyaTime.Offset);
        var due = local.AddMonths(months);
        return (IsMonthEnd(DateOnly.FromDateTime(local.DateTime)) ? ToMonthEnd(due) : due).ToUniversalTime();
    }

    /// <summary>The month after the last of <paramref name="dueDates"/>, on the day of the month they fall on.</summary>
    public static DateTimeOffset Next(IReadOnlyCollection<DateTimeOffset> dueDates)
    {
        var days = dueDates.Select(KenyaTime.DateOf).ToArray();
        var next = dueDates.Max().ToOffset(KenyaTime.Offset).AddMonths(1);

        if (days.All(IsMonthEnd))
        {
            return ToMonthEnd(next).ToUniversalTime();
        }

        // February shortens a due day of 29 to 31, so the longest one is the loan's own.
        var day = Math.Min(days.Max(date => date.Day), DateTime.DaysInMonth(next.Year, next.Month));
        return next.AddDays(day - next.Day).ToUniversalTime();
    }

    private static bool IsMonthEnd(DateOnly date) => date.Day == DateTime.DaysInMonth(date.Year, date.Month);

    private static DateTimeOffset ToMonthEnd(DateTimeOffset date) => date.AddDays(DateTime.DaysInMonth(date.Year, date.Month) - date.Day);
}
