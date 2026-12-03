namespace NoMorePaper.Application.Calendar;

/// <summary>
/// What a <see cref="CalendarProblem"/> means for the connection: its status afterwards, the word stored as
/// <c>problem</c>, and the coarse class of the metric <c>nomorepaper.calendar.failed</c>. Pure logic.
/// </summary>
public static class CalendarProblems
{
    /// <summary>Stored problem when the credentials cannot be decrypted any more (key ring lost).</summary>
    public const string Secret = "secret";

    /// <summary>Stored problem when this host cannot write events (e.g. its time zone is unknown).</summary>
    public const string Host = "host";

    /// <summary>Stored problem when the sync of the account broke off with an unexpected error (log 5910).</summary>
    public const string Internal = "internal";

    /// <summary>The status after a run that failed with <paramref name="problem"/>.</summary>
    public static CalendarSyncStatus StatusAfter(CalendarProblem problem) => problem switch
    {
        CalendarProblem.Auth => CalendarSyncStatus.AuthFailed,
        CalendarProblem.Throttled => CalendarSyncStatus.Throttled,
        _ => CalendarSyncStatus.Failing,
    };

    /// <summary>The word stored with the connection; at most 32 characters.</summary>
    public static string Word(CalendarProblem problem) => problem switch
    {
        CalendarProblem.Auth => "auth",
        CalendarProblem.Refused => "refused",
        CalendarProblem.Conflict => "conflict",
        CalendarProblem.Throttled => "throttled",
        CalendarProblem.NoCalendar => "no-calendar",
        CalendarProblem.Network => "network",
        _ => "protocol",
    };

    /// <summary>Tag of the failure metric: <c>auth</c>, <c>throttled</c>, <c>network</c> or <c>protocol</c> (everything else).</summary>
    public static string MetricClass(CalendarProblem problem) => problem switch
    {
        CalendarProblem.Auth => "auth",
        CalendarProblem.Throttled => "throttled",
        CalendarProblem.Network => "network",
        _ => "protocol",
    };
}
