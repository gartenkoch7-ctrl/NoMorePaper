namespace NoMorePaper.Application.Calendar;

/// <summary>How the sync of one account ended (<see cref="SyncCalendar"/>).</summary>
public enum CalendarSyncOutcome
{
    /// <summary>The account has no calendar connected.</summary>
    NotConnected,

    /// <summary>Not tried: the credentials were refused, or iCloud asked for a pause that is not over.</summary>
    Waiting,

    /// <summary>The calendar holds what it should.</summary>
    Synced,

    /// <summary>A request failed, or the calendar refused some events; the status says how it goes on.</summary>
    Failed,

    /// <summary>The account disconnected or connected another calendar while it ran.</summary>
    Disconnected,
}
