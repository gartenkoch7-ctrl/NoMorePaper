using System.Globalization;
using System.Text.RegularExpressions;

namespace NoMorePaper.Application.Recognition;

/// <summary>
/// Whether a day of a month is written in a text, with or without year: <c>15.12.</c>, <c>15.12.2026</c>,
/// <c>15/12/26</c>, <c>2026-12-15</c>, <c>15. Dezember</c>, <c>15 Dez.</c>, <c>December 15</c>, <c>15th December</c>.
/// A deadline whose day the text does not name was made up (ADR-0028, F6). Leading zeros and case do not
/// matter; month names are German or English, also cut short (<c>Dez</c>, <c>Sept</c>) or without umlaut (<c>Maerz</c>).
/// </summary>
public static partial class DayMonthNotation
{
    // Full names per month (1–12); a word of at least three letters that starts one of them names the month.
    private static readonly string[][] s_monthNames =
    [
        ["januar", "january", "jänner", "jaenner"],
        ["februar", "february"],
        ["märz", "maerz", "marz", "march"],
        ["april"],
        ["mai", "may"],
        ["juni", "june"],
        ["juli", "july"],
        ["august"],
        ["september"],
        ["oktober", "october"],
        ["november"],
        ["dezember", "december"],
    ];

    /// <param name="day">Day of the month, 1–31.</param>
    /// <param name="month">Month, 1–12.</param>
    public static bool AppearsIn(int day, int month, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Mentions(text).Any(found => found == (day, month));
    }

    /// <summary>Every day and month the text names, in the order found; numbers that are no day or month are skipped.</summary>
    public static IEnumerable<(int Day, int Month)> Mentions(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (Match match in GermanDates().Matches(text))
        {
            if (Valid(Number(match, "day"), Number(match, "month")) is { } found)
            {
                yield return found;
            }
        }

        foreach (Match match in SlashDates().Matches(text))
        {
            // 12/05/2026 may be 12 May or December 5; both count, the check only has to find the day named.
            var (first, second) = (Number(match, "first"), Number(match, "second"));
            if (Valid(first, second) is { } dayFirst)
            {
                yield return dayFirst;
            }

            if (Valid(second, first) is { } monthFirst)
            {
                yield return monthFirst;
            }
        }

        foreach (Match match in IsoDates().Matches(text))
        {
            if (Valid(Number(match, "day"), Number(match, "month")) is { } found)
            {
                yield return found;
            }
        }

        foreach (Match match in DayBeforeName().Matches(text).Concat(NameBeforeDay().Matches(text)))
        {
            if (MonthOf(match.Groups["name"].Value) is { } month && Valid(Number(match, "day"), month) is { } found)
            {
                yield return found;
            }
        }
    }

    /// <summary>The month a word names (<c>Dezember</c>, <c>Dec</c>, <c>Sept</c>), or <c>null</c>.</summary>
    public static int? MonthOf(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        var lower = word.ToLowerInvariant();
        if (lower.Length < 3)
        {
            return null;
        }

        for (var index = 0; index < s_monthNames.Length; index++)
        {
            if (s_monthNames[index].Any(name => name.StartsWith(lower, StringComparison.Ordinal)))
            {
                return index + 1;
            }
        }

        return null;
    }

    private static int Number(Match match, string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    private static (int, int)? Valid(int day, int month) => day is >= 1 and <= 31 && month is >= 1 and <= 12 ? (day, month) : null;

    // "15.12." and "15.12.2026"; the second dot keeps decimal numbers ("3.5 kg") out.
    [GeneratedRegex(@"(?<!\d)(?<day>\d{1,2})\.\s?(?<month>\d{1,2})\.")]
    private static partial Regex GermanDates();

    // "15/12/2026", "15-12-26"; only with a year, since "3/4" is mostly a fraction.
    [GeneratedRegex(@"(?<!\d)(?<first>\d{1,2})[/-](?<second>\d{1,2})[/-](?:\d{4}|\d{2})(?!\d)")]
    private static partial Regex SlashDates();

    [GeneratedRegex(@"(?<!\d)\d{4}-(?<month>\d{1,2})-(?<day>\d{1,2})(?!\d)")]
    private static partial Regex IsoDates();

    // "15. Dezember", "15 Dez", "15th December", "15. of May".
    [GeneratedRegex(@"(?<!\d)(?<day>\d{1,2})(?:\.|st|nd|rd|th)?\s*(?:of\s+)?(?<name>\p{L}{3,})", RegexOptions.IgnoreCase)]
    private static partial Regex DayBeforeName();

    // "December 15", "Dec. 15th"; not the year in "Dezember 2026".
    [GeneratedRegex(@"(?<!\p{L})(?<name>\p{L}{3,})\.?\s*(?<day>\d{1,2})(?:st|nd|rd|th)?(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex NameBeforeDay();
}
