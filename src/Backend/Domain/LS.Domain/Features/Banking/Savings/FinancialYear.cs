namespace LS.Domain.Features.Banking.Savings;

/// <summary>Twelve months ending in <paramref name="EndMonth"/> of <paramref name="Year"/>; named after the year it ends in.</summary>
public readonly record struct FinancialYear(int Year, int EndMonth)
{
    public DateOnly End => new(Year, EndMonth, DateTime.DaysInMonth(Year, EndMonth));

    public DateOnly Start => End.AddDays(1).AddYears(-1);

    public int Days => End.DayNumber - Start.DayNumber + 1;

    public static FinancialYear Containing(DateOnly date, int endMonth) => new(date.Month <= endMonth ? date.Year : date.Year + 1, endMonth);
}
