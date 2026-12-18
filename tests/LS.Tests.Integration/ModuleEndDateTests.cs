extern alias Blazor;
using Blazor::LS.UI.Blazor.Features.ControlPlane.Tenants;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>An operator picks the last day a module works; it stops at the midnight after it, in East Africa Time.</summary>
public sealed class ModuleEndDateTests
{
    [Fact]
    public void The_last_day_is_whole_and_survives_a_round_trip()
    {
        var lastDay = new DateTime(2026, 12, 31);

        var expiry = ModuleEndDate.ToExpiry(lastDay);

        Assert.Equal(new DateTimeOffset(2026, 12, 31, 21, 0, 0, TimeSpan.Zero), expiry);
        Assert.Equal(TimeSpan.Zero, expiry!.Value.Offset);
        Assert.Equal(lastDay, ModuleEndDate.ToLastDay(expiry));
        Assert.Null(ModuleEndDate.ToExpiry(null));
        Assert.Null(ModuleEndDate.ToLastDay(null));
    }

    [Fact]
    public void Today_follows_east_africa_not_the_server()
    {
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(new DateTimeOffset(2026, 12, 31, 22, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTime(2027, 1, 1), ModuleEndDate.Today(clock));
    }
}
