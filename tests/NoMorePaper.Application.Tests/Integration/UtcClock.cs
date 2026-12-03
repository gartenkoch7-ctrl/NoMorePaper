namespace NoMorePaper.Application.Tests.Integration;

/// <summary>A fixed moment whose local time is UTC, so "today" does not depend on the test machine's time zone.</summary>
internal sealed class UtcClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
