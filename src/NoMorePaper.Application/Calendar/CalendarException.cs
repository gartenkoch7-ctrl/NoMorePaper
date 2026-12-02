namespace NoMorePaper.Application.Calendar;

/// <summary>
/// A request of the <see cref="ICalendarClient"/> failed. The message names only the operation and the
/// <see cref="Problem"/>: never the Apple ID, an address or the event.
/// </summary>
public sealed class CalendarException : Exception
{
    public CalendarException()
        : this(CalendarProblem.Protocol, "The calendar request failed.")
    {
    }

    public CalendarException(string message)
        : this(CalendarProblem.Protocol, message)
    {
    }

    public CalendarException(string message, Exception innerException)
        : this(CalendarProblem.Protocol, message, innerException)
    {
    }

    public CalendarException(CalendarProblem problem, string message, Exception? innerException = null, TimeSpan? retryAfter = null)
        : base(message, innerException)
    {
        Problem = problem;
        RetryAfter = retryAfter;
    }

    public CalendarProblem Problem { get; }

    /// <summary>How long the calendar asked to wait (<see cref="CalendarProblem.Throttled"/>); <c>null</c> when it did not say.</summary>
    public TimeSpan? RetryAfter { get; }
}
