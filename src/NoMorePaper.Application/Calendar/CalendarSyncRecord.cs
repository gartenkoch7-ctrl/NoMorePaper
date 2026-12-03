namespace NoMorePaper.Application.Calendar;

/// <summary>What a sync run leaves on the connection.</summary>
/// <param name="Problem">Technical class of the failure; <c>null</c> after a good run.</param>
/// <param name="SyncedAt">Set after a good run; <c>null</c> keeps the stored time.</param>
/// <param name="FullSyncAt">Set after a good run that compared every version; <c>null</c> keeps the stored time.</param>
/// <param name="At">When the run ended; becomes the row's <c>updated_at</c>.</param>
public sealed record CalendarSyncRecord(CalendarSyncStatus Status, string? Problem, DateTimeOffset? SyncedAt, DateTimeOffset? FullSyncAt, DateTimeOffset At)
{
    public static CalendarSyncRecord Success(DateTimeOffset at, bool full) => new(CalendarSyncStatus.Ok, null, at, full ? at : null, at);

    public static CalendarSyncRecord Failure(CalendarSyncStatus status, string problem, DateTimeOffset at) => new(status, problem, null, null, at);

    /// <summary>
    /// The run went through, but the calendar did not take some events: the time of the last sync advances, the
    /// status shows the problem. The time of the last comparison does not, so a skipped repair is tried again.
    /// </summary>
    public static CalendarSyncRecord Partial(string problem, DateTimeOffset at) => new(CalendarSyncStatus.Failing, problem, at, null, at);
}
