namespace NoMorePaper.Application.Calendar;

/// <summary>State of a connected calendar after its last sync; stored by name in <c>calendar_connections.status</c>.</summary>
public enum CalendarSyncStatus
{
    /// <summary>The last sync worked, or none ran since connecting.</summary>
    Ok,

    /// <summary>iCloud refused the credentials, or they cannot be read any more: no sync until new ones are entered.</summary>
    AuthFailed,

    /// <summary>iCloud asked to slow down: the sync pauses for <see cref="SyncCalendar.ThrottlePause"/>.</summary>
    Throttled,

    /// <summary>The last sync failed for another reason; the next run tries again.</summary>
    Failing,
}
