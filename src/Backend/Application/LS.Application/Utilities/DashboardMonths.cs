using System.Globalization;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Utilities;

/// <summary>The trailing calendar months a dashboard chart covers, in East Africa Time.</summary>
internal sealed class DashboardMonths
{
    private static readonly TimeSpan _eastAfricaTime = TimeSpan.FromHours(3);
    private readonly DateTimeOffset[] _starts;

    public DashboardMonths(DateTimeOffset now, int count)
    {
        var local = now.ToOffset(_eastAfricaTime);
        var current = new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, _eastAfricaTime);
        _starts = [.. Enumerable.Range(0, count).Select(index => current.AddMonths(index - count + 1))];
        YearStart = new DateTimeOffset(local.Year, 1, 1, 0, 0, 0, _eastAfricaTime).ToUniversalTime();
    }

    /// <summary>When the first month starts, in UTC as PostgreSQL requires.</summary>
    public DateTimeOffset Start => _starts[0].ToUniversalTime();

    /// <summary>When the current year starts, in UTC.</summary>
    public DateTimeOffset YearStart { get; }

    /// <summary>The current month.</summary>
    public DateTimeOffset Current => _starts[^1];

    /// <summary>Each month's label with its first and last instant, in UTC.</summary>
    public IEnumerable<(string Label, DateTimeOffset From, DateTimeOffset To)> Ranges =>
        _starts.Select(start => (Label(start), start.ToUniversalTime(), start.AddMonths(1).AddMicroseconds(-1).ToUniversalTime()));

    /// <summary>Totals the values by month, with a zero for a month that has none.</summary>
    public List<DashboardPointResponse> Total(IEnumerable<(DateTimeOffset Date, decimal Value)> values)
    {
        var totals = values.ToLookup(
            value =>
            {
                var local = value.Date.ToOffset(_eastAfricaTime);

                return (local.Year, local.Month);
            },
            value => value.Value);

        return [.. _starts.Select(start => new DashboardPointResponse(Label(start), totals[(start.Year, start.Month)].Sum()))];
    }

    private static string Label(DateTimeOffset month) => month.ToString("MMM yy", CultureInfo.InvariantCulture);
}
