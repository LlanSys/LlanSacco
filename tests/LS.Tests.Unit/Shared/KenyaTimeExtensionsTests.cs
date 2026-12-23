using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Extensions;

namespace LS.Tests.Unit.Shared;

public sealed class KenyaTimeExtensionsTests
{
    [Theory]
    [InlineData("2026-12-08T20:59:59Z", 8)]
    [InlineData("2026-12-08T21:00:00Z", 9)]
    [InlineData("2026-12-08T23:49:50Z", 9)]
    [InlineData("2026-12-09T00:00:00Z", 9)]
    public void The_day_shown_is_the_day_the_register_filters_by(string moment, int day)
    {
        var posted = DateTimeOffset.Parse(moment, System.Globalization.CultureInfo.InvariantCulture);

        var shown = posted.ToKenyaTime();

        Assert.Equal(day, shown.Day);
        Assert.Equal(KenyaTime.DateOf(posted), DateOnly.FromDateTime(shown.DateTime));
        Assert.Equal(posted, shown);
    }
}
