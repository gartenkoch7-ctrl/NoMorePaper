namespace NoMorePaper.Application.Calendar;

/// <summary>What became of connecting a calendar (<see cref="ConnectCalendar"/>).</summary>
public enum CalendarConnectOutcome
{
    /// <summary>iCloud accepted the credentials; the calendar is connected and the Worker syncs it.</summary>
    Connected,

    /// <summary>Apple ID missing or too long; nothing was sent to iCloud.</summary>
    InvalidAppleId,

    /// <summary>Password missing or too long (the Apple ID was fine); nothing was sent to iCloud.</summary>
    InvalidPassword,

    /// <summary>iCloud refused the Apple ID or the password.</summary>
    AuthRefused,

    /// <summary>iCloud could not be reached, asked to slow down, or did not offer a calendar.</summary>
    Unreachable,

    /// <summary>The signed-in account was removed meanwhile.</summary>
    AccountGone,
}
