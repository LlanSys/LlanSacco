namespace LS.Domain.Shared.ValueObjects;

/// <summary>Business days run from midnight to midnight in Kenya.</summary>
public static class KenyaTime
{
    public static TimeSpan Offset { get; } = TimeSpan.FromHours(3);

    public static DateOnly DateOf(DateTimeOffset moment) => DateOnly.FromDateTime(moment.ToOffset(Offset).DateTime);
}
