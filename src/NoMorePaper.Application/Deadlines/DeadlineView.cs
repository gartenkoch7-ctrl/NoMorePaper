using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>A deadline as one account sees it, with what the lists show next to it.</summary>
/// <param name="DocumentTitle">The title of the document it belongs to.</param>
/// <param name="Correspondent">The name of the document's correspondent; <c>null</c> when it has none.</param>
/// <param name="CanEdit">The account may edit the document, so it may change the deadline (<c>Document.CanEdit</c>).</param>
/// <param name="InCalendar">An event for it is in the account's calendar (<c>calendar_events</c>).</param>
public sealed record DeadlineView(Deadline Deadline, string DocumentTitle, string? Correspondent, bool CanEdit, bool InCalendar);
