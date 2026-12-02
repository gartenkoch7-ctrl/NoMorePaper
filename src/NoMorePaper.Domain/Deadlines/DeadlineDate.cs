namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// Turns what the LLM read off a document into a due date (ADR-0028, F6): the LLM only copies dates and
/// spans, the app does the arithmetic. Pure, so every case is a unit test.
/// </summary>
public static class DeadlineDate
{
    /// <summary>
    /// The due date: a full <paramref name="date"/> as it is; else a <paramref name="day"/> and
    /// <paramref name="month"/> without year on the next such day on or after <paramref name="documentDate"/>;
    /// else a <paramref name="relative"/> span from <paramref name="documentDate"/>.
    /// </summary>
    /// <param name="date">A date with year, e.g. "15.12.2026".</param>
    /// <param name="relative">A span such as "within 14 days"; counted from the document date.</param>
    /// <param name="day">Day of a date without year, e.g. 15 for "bis 15. Dezember"; needs <paramref name="month"/>.</param>
    /// <param name="month">Month of a date without year (1–12); needs <paramref name="day"/>.</param>
    /// <param name="documentDate">The date printed on the document, or the day it arrived when it has none.</param>
    /// <returns>The due date, or <c>null</c> when nothing usable is given or the day does not exist (31 April).</returns>
    public static DateOnly? Resolve(DateOnly? date, RelativeSpan? relative, int? day, int? month, DateOnly documentDate)
    {
        if (date is { } full)
        {
            return full;
        }

        if (day is { } d && month is { } m)
        {
            return NextOccurrence(d, m, documentDate);
        }

        return relative?.From(documentDate);
    }

    // The year of the document date, or the next one when that day has gone by already. 29 February
    // exists only in leap years; when neither year has it, there is no such date.
    private static DateOnly? NextOccurrence(int day, int month, DateOnly onOrAfter)
    {
        if (month is < 1 or > 12 || day < 1)
        {
            return null;
        }

        for (var year = onOrAfter.Year; year <= onOrAfter.Year + 1 && year <= DateOnly.MaxValue.Year; year++)
        {
            if (day > DateTime.DaysInMonth(year, month))
            {
                continue;
            }

            var candidate = new DateOnly(year, month, day);
            if (candidate >= onOrAfter)
            {
                return candidate;
            }
        }

        return null;
    }
}
