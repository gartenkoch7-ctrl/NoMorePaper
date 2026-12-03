using NoMorePaper.Contracts.Deadlines;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// What <c>DeadlineEditForm</c> hands over on "Speichern": the date is set, the time only for an appointment,
/// the description trimmed or <c>null</c>.
/// </summary>
public sealed record DeadlineFormValues(DeadlineKindDto Kind, DateOnly DueDate, TimeOnly? DueTime, string? What)
{
    public DeadlineChangeDto ToChange() => new(Kind, DueDate, DueTime, What);

    public DeadlineCreateDto ToCreate() => new(Kind, DueDate, DueTime, What);
}
