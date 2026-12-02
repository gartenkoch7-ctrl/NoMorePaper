namespace NoMorePaper.Application.Calendar;

/// <summary>
/// A deadline as an event in an account's calendar (ADR-0012, ADR-0028): a title and a link, nothing else of
/// the document. The same values always give the same event, so an unchanged deadline is never written again.
/// </summary>
/// <param name="DeadlineId">Makes the UID (<see cref="Uid"/>) and the address of the event.</param>
/// <param name="Title">"Kind: correspondent" (<c>DeadlineTitle</c>); never an amount or a description.</param>
/// <param name="Link">The document in the app; <c>null</c> without <c>NoMorePaper:PublicUrl</c>.</param>
/// <param name="Date">The due day.</param>
/// <param name="Time">Local time of an appointment (one hour long); <c>null</c> for an all-day event.</param>
/// <param name="LeadDays">The alarm rings this many days before, at 9:00 local time (0–90).</param>
/// <param name="Stamp">When the deadline last changed; fixed so the same deadline gives the same event.</param>
public sealed record CalendarEvent(Guid DeadlineId, string Title, Uri? Link, DateOnly Date, TimeOnly? Time, int LeadDays, DateTimeOffset Stamp)
{
    /// <summary>The UID of the event in the calendar: <c>&lt;deadlineId&gt;@nomorepaper</c>.</summary>
    public string Uid => $"{DeadlineId:D}@nomorepaper";
}
