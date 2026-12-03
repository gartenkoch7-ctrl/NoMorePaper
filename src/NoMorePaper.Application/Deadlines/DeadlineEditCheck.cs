using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>Checks the values of an edit the way the domain does, before anything is looked up. Pure logic.</summary>
internal static class DeadlineEditCheck
{
    // Any non-empty id: the deadline is thrown away.
    private static readonly Guid s_anyDocument = new("00000000-0000-0000-0000-000000000001");

    /// <summary>The earliest and latest day a deadline may have; a missing date arrives as the first day of year 1.</summary>
    public static readonly DateOnly Earliest = new(1900, 1, 1);

    /// <inheritdoc cref="Earliest"/>
    public static readonly DateOnly Latest = new(2199, 12, 31);

    /// <summary>
    /// Whether <see cref="Deadline"/> accepts the values (a known kind, a time only for an appointment, a short
    /// description) and the day lies between <see cref="Earliest"/> and <see cref="Latest"/>.
    /// </summary>
    public static bool IsValid(DeadlineEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (edit.DueDate < Earliest || edit.DueDate > Latest)
        {
            return false;
        }

        try
        {
            // The deadline itself is thrown away: creating it is the domain's own check.
            _ = Deadline.CreateManual(s_anyDocument, edit.Kind, edit.DueDate, edit.DueTime, edit.What, DateTimeOffset.UnixEpoch);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
