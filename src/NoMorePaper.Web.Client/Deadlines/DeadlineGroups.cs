using NoMorePaper.Contracts.Deadlines;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// The deadlines of the page sorted into their groups. Pure logic: "today" is passed in (the page takes it
/// from its <see cref="TimeProvider"/>), so the groups follow the browser's day, not the server's.
/// </summary>
public sealed record DeadlineGroups(
    IReadOnlyList<DeadlineDto> New,
    IReadOnlyList<DeadlineDto> Overdue,
    IReadOnlyList<DeadlineDto> Week,
    IReadOnlyList<DeadlineDto> Later,
    IReadOnlyList<DeadlineDto> Done)
{
    /// <summary>The groups of open deadlines, in page order; "Done" comes after them behind its switch.</summary>
    public static IReadOnlyList<DeadlineGroup> OpenGroups { get; } =
        [DeadlineGroup.New, DeadlineGroup.Overdue, DeadlineGroup.Week, DeadlineGroup.Later];

    public static DeadlineGroups Empty { get; } = new([], [], [], [], []);

    public IReadOnlyList<DeadlineDto> this[DeadlineGroup group] => group switch
    {
        DeadlineGroup.New => New,
        DeadlineGroup.Overdue => Overdue,
        DeadlineGroup.Week => Week,
        DeadlineGroup.Later => Later,
        _ => Done,
    };

    /// <summary>
    /// Open deadlines that are neither new nor overdue ("4 offen" in the summary of Stitch 17); appointments and
    /// expiries whose day has gone by stay out, as on the server (<c>OpenDeadlines</c>).
    /// </summary>
    public int OpenCount(DateOnly today) => Week.Concat(Later).Count(deadline => !IsPast(deadline, today));

    /// <summary>
    /// Overdue deadlines for the summary, the newly recognized ones included (they keep their "Überfällig" mark
    /// in "Neu erkannt"), so the number matches the start page and the server.
    /// </summary>
    public int OverdueCount(DateOnly today) => Overdue.Count + New.Count(deadline => IsOverdue(deadline, today));

    /// <summary>Whether any deadline is still open; otherwise the page says "Keine offenen Fristen.".</summary>
    public bool HasOpen => New.Count + Overdue.Count + Week.Count + Later.Count > 0;

    /// <summary>
    /// Sorts <paramref name="deadlines"/> into the groups, each by due date and time. Dismissed deadlines
    /// belong to no group (the server does not send them; they would not be shown anyway).
    /// </summary>
    public static DeadlineGroups From(IEnumerable<DeadlineDto> deadlines, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(deadlines);
        var sorted = deadlines
            .Where(deadline => deadline.State != DeadlineStateDto.Dismissed)
            .OrderBy(deadline => deadline.DueDate)
            .ThenBy(deadline => deadline.DueTime ?? TimeOnly.MinValue)
            .ToList();
        var groups = sorted.ToLookup(deadline => GroupOf(deadline, today));
        return new DeadlineGroups(
            [.. groups[DeadlineGroup.New]],
            [.. groups[DeadlineGroup.Overdue]],
            [.. groups[DeadlineGroup.Week]],
            [.. groups[DeadlineGroup.Later]],
            [.. groups[DeadlineGroup.Done]]);
    }

    /// <summary>The group of one deadline that is open or done.</summary>
    public static DeadlineGroup GroupOf(DeadlineDto deadline, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(deadline);
        if (deadline.State != DeadlineStateDto.Open)
        {
            return DeadlineGroup.Done;
        }

        if (deadline.Automatic)
        {
            return DeadlineGroup.New;
        }

        if (IsOverdue(deadline, today))
        {
            return DeadlineGroup.Overdue;
        }

        return deadline.DueDate <= EndOfWeek(today) ? DeadlineGroup.Week : DeadlineGroup.Later;
    }

    /// <summary>
    /// An appointment or expiry whose day has gone by: past, never overdue. The server's flag counts from the
    /// server's day; the kind rule counts from the browser's, so a list loaded before midnight stays right.
    /// </summary>
    public static bool IsPast(DeadlineDto deadline, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(deadline);
        return deadline.Past
            || ((deadline.Kind is DeadlineKindDto.Appointment or DeadlineKindDto.Expiry) && deadline.DueDate < today);
    }

    /// <summary>Open, the due day has gone by, and not past.</summary>
    public static bool IsOverdue(DeadlineDto deadline, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(deadline);
        return deadline.State == DeadlineStateDto.Open && deadline.DueDate < today && !IsPast(deadline, today);
    }

    /// <summary>Days since the due date of an overdue deadline ("Überfällig seit 3 Tagen"); 0 when it is not overdue.</summary>
    public static int OverdueDays(DeadlineDto deadline, DateOnly today) =>
        IsOverdue(deadline, today) ? today.DayNumber - deadline.DueDate.DayNumber : 0;

    /// <summary>The Sunday that ends the week of <paramref name="today"/> (weeks run Monday to Sunday); today on a Sunday.</summary>
    public static DateOnly EndOfWeek(DateOnly today) => today.AddDays((7 - (int)today.DayOfWeek) % 7);
}
