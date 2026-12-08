namespace LS.Domain.Shared.ValueObjects;

/// <summary>Business days run from midnight to midnight in Kenya.</summary>
public static class KenyaTime
{
    public static TimeSpan Offset { get; } = TimeSpan.FromHours(3);

    /// <summary>The first moment of <paramref name="date"/>, in UTC as PostgreSQL requires.</summary>
    public static DateTimeOffset StartOf(DateOnly date) =>
        new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime();

    /// <summary>The last moment of <paramref name="date"/> that PostgreSQL can store, in UTC.</summary>
    public static DateTimeOffset EndOf(DateOnly date) => StartOf(date.AddDays(1)).AddMicroseconds(-1);

    public static DateOnly DateOf(DateTimeOffset moment) => DateOnly.FromDateTime(moment.ToOffset(Offset).DateTime);
}
