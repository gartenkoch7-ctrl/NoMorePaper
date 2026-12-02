namespace NoMorePaper.Application.Deadlines;

/// <summary>"Today" for deadlines: the UTC date, as the deadline stage counts it. Pure logic; the caller reads the clock.</summary>
public static class DeadlineClock
{
    /// <param name="now">The current moment, from the injected <see cref="TimeProvider"/>.</param>
    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);
}
