namespace NoMorePaper.Application.Calendar;

/// <summary>Why a request to the calendar failed (<see cref="CalendarException"/>); a technical class, never content.</summary>
public enum CalendarProblem
{
    /// <summary>The calendar refused the Apple ID or password (HTTP 401): revoked or wrong; nothing helps but a new one.</summary>
    Auth,

    /// <summary>The calendar refused the request itself (HTTP 403), e.g. a read-only calendar.</summary>
    Refused,

    /// <summary>
    /// The event is not in the state the write expected (HTTP 412): changed in the calendar, gone, or already
    /// there. The caller writes again without a condition, since NoMorePaper leads (ADR-0012).
    /// </summary>
    Conflict,

    /// <summary>The calendar asked to slow down (HTTP 429 or 503); see <see cref="CalendarException.RetryAfter"/>.</summary>
    Throttled,

    /// <summary>
    /// There is no calendar "NoMorePaper": iCloud refused to create one (ADR-0028, F11), or it was deleted. The
    /// household creates it once on the iPhone; it is then found by its name.
    /// </summary>
    NoCalendar,

    /// <summary>The calendar answered in an unexpected way (status, XML); the client may need an update.</summary>
    Protocol,

    /// <summary>The calendar is not reachable, did not answer in time, or failed on its side (HTTP 5xx).</summary>
    Network,
}
