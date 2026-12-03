namespace NoMorePaper.Application.Calendar;

/// <summary>What became of disconnecting a calendar (<see cref="DisconnectCalendar"/>).</summary>
public enum CalendarDisconnectOutcome
{
    /// <summary>The events were taken out of the calendar as far as it allowed, and the connection is removed.</summary>
    Disconnected,

    /// <summary>No calendar was connected.</summary>
    NotConnected,

    /// <summary>iCloud could not be reached or asked to slow down: the connection stays, so the events can still be taken out.</summary>
    Unreachable,

    /// <summary>The signed-in account was removed meanwhile.</summary>
    AccountGone,
}
