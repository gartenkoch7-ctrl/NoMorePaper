using NoMorePaper.Application.Deadlines;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Server.Classification;

namespace NoMorePaper.Server.Deadlines;

/// <summary>Maps the deadlines of Application and Domain to the Contracts DTOs and back. Pure logic.</summary>
internal static class DeadlineMapping
{
    /// <param name="today">The day "past" is counted from (<see cref="DeadlineClock"/>).</param>
    public static DeadlineDto ToDto(this DeadlineView view, DateOnly today)
    {
        var deadline = view.Deadline;
        return new DeadlineDto(
            deadline.Id,
            deadline.DocumentId,
            view.DocumentTitle,
            deadline.Kind.ToDto(),
            deadline.DueDate,
            deadline.DueTime,
            deadline.What,
            deadline.Amount?.ToDto(),
            deadline.State.ToDto(),
            deadline.IsAutomatic,
            deadline.IsPast(today),
            view.CanEdit,
            view.InCalendar,
            view.Correspondent);
    }

    public static UpcomingDeadlinesDto ToDto(this UpcomingDeadlines upcoming, DateOnly today) =>
        new(upcoming.Overdue, [.. upcoming.Next.Select(view => view.ToDto(today))]);

    public static DeadlineKindSettingDto ToDto(this DeadlineKindSetting setting) =>
        new(setting.Kind.ToDto(), setting.Adoption.ToDto(), setting.LeadDays);

    /// <summary>The values of a request; <c>null</c> for a kind outside the enum, which the JSON converter lets through.</summary>
    public static DeadlineEdit? ToEdit(DeadlineKindDto kind, DateOnly dueDate, TimeOnly? dueTime, string? what) =>
        kind.ToDomain() is { } known ? new DeadlineEdit(known, dueDate, dueTime, what) : null;

    /// <summary>The setting of a request; <c>null</c> for an unknown kind or adoption, or a lead time outside 0 to 90 days.</summary>
    public static DeadlineKindSetting? ToDomain(this DeadlineKindSettingDto dto)
    {
        if (dto.Kind.ToDomain() is not { } kind || dto.Adoption.ToDomain() is not { } adoption)
        {
            return null;
        }

        try
        {
            return new DeadlineKindSetting(kind, adoption, dto.LeadDays);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    public static DeadlineKindDto ToDto(this DeadlineKind kind) => kind switch
    {
        DeadlineKind.Payment => DeadlineKindDto.Payment,
        DeadlineKind.Cancellation => DeadlineKindDto.Cancellation,
        DeadlineKind.Appointment => DeadlineKindDto.Appointment,
        DeadlineKind.Expiry => DeadlineKindDto.Expiry,
        DeadlineKind.Objection => DeadlineKindDto.Objection,
        DeadlineKind.Submission => DeadlineKindDto.Submission,
        DeadlineKind.Other => DeadlineKindDto.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind."),
    };

    public static DeadlineKind? ToDomain(this DeadlineKindDto kind) => kind switch
    {
        DeadlineKindDto.Payment => DeadlineKind.Payment,
        DeadlineKindDto.Cancellation => DeadlineKind.Cancellation,
        DeadlineKindDto.Appointment => DeadlineKind.Appointment,
        DeadlineKindDto.Expiry => DeadlineKind.Expiry,
        DeadlineKindDto.Objection => DeadlineKind.Objection,
        DeadlineKindDto.Submission => DeadlineKind.Submission,
        DeadlineKindDto.Other => DeadlineKind.Other,
        _ => null,
    };

    public static DeadlineStateDto ToDto(this DeadlineState state) => state switch
    {
        DeadlineState.Open => DeadlineStateDto.Open,
        DeadlineState.Done => DeadlineStateDto.Done,
        DeadlineState.Dismissed => DeadlineStateDto.Dismissed,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown state."),
    };

    private static DeadlineAdoptionDto ToDto(this DeadlineAdoption adoption) => adoption switch
    {
        DeadlineAdoption.Automatic => DeadlineAdoptionDto.Automatic,
        DeadlineAdoption.AfterConfirmation => DeadlineAdoptionDto.AfterConfirmation,
        DeadlineAdoption.Never => DeadlineAdoptionDto.Never,
        _ => throw new ArgumentOutOfRangeException(nameof(adoption), adoption, "Unknown adoption."),
    };

    private static DeadlineAdoption? ToDomain(this DeadlineAdoptionDto adoption) => adoption switch
    {
        DeadlineAdoptionDto.Automatic => DeadlineAdoption.Automatic,
        DeadlineAdoptionDto.AfterConfirmation => DeadlineAdoption.AfterConfirmation,
        DeadlineAdoptionDto.Never => DeadlineAdoption.Never,
        _ => null,
    };
}
