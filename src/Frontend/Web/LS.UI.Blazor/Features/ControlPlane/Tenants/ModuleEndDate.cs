namespace LS.UI.Blazor.Features.ControlPlane.Tenants;

/// <summary>
/// A module's end is stored as the moment it stops. People choose the last day it works, in East Africa Time, which has no
/// daylight saving.
/// </summary>
internal static class ModuleEndDate
{
    private static readonly TimeSpan EastAfricaTime = TimeSpan.FromHours(3);

    public static DateTime Today(TimeProvider clock) => clock.GetUtcNow().ToOffset(EastAfricaTime).Date;

    public static DateTimeOffset? ToExpiry(DateTime? lastDay)
        => lastDay is { } day
            ? new DateTimeOffset(DateTime.SpecifyKind(day.Date.AddDays(1), DateTimeKind.Unspecified), EastAfricaTime).ToUniversalTime()
            : null;

    public static DateTime? ToLastDay(DateTimeOffset? expiry) => expiry?.AddTicks(-1).ToOffset(EastAfricaTime).Date;
}
