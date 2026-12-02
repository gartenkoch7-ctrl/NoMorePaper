using NoMorePaper.Contracts.Classification;

namespace NoMorePaper.Contracts.Deadlines;

/// <summary>
/// A deadline as the signed-in account sees it (<c>GET /api/deadlines</c>, <c>GET /api/deadlines/upcoming</c>,
/// <c>GET /api/documents/{id}/deadlines</c>).
/// </summary>
/// <param name="DocumentTitle">The title of the document it belongs to.</param>
/// <param name="DueTime">Time of day, local time; only for <see cref="DeadlineKindDto.Appointment"/>.</param>
/// <param name="What">What is to be done, at most 80 characters; <c>null</c> when nothing is said.</param>
/// <param name="Amount">The amount to pay, as recognized; <c>null</c> when there is none.</param>
/// <param name="Automatic">Recognized by the local LLM and not confirmed yet ("recognized automatically").</param>
/// <param name="Past">An appointment or expiry whose day has gone by; never overdue.</param>
/// <param name="CanEdit">The account may confirm, dismiss, check off and change it (it may edit the document).</param>
/// <param name="InCalendar">An event for it is in the account's iCloud calendar.</param>
/// <param name="Correspondent">Name of the document's correspondent; <c>null</c> when it has none.</param>
public sealed record DeadlineDto(
    Guid Id,
    Guid DocumentId,
    string DocumentTitle,
    DeadlineKindDto Kind,
    DateOnly DueDate,
    TimeOnly? DueTime,
    string? What,
    MoneyDto? Amount,
    DeadlineStateDto State,
    bool Automatic,
    bool Past,
    bool CanEdit,
    bool InCalendar,
    string? Correspondent);
