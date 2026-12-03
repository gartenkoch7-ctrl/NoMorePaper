using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// The filter before the deadline stage asks the local LLM (ADR-0028): a text may hold a deadline only when it
/// has a signal word (zahlbar, fällig, bis zum, Frist, kündigen, Termin, gültig bis, Widerspruch, due, expires …)
/// and a date or a span ("binnen 14 Tagen"). The LLM then reads only the text around the signal words
/// (<see cref="Excerpts"/>), which keeps the request short. Pure logic; German and English.
/// </summary>
public static partial class DeadlineHints
{
    /// <summary>Characters kept before and after each signal word.</summary>
    public const int Radius = 300;

    /// <summary>Most characters of all excerpts together, separators included.</summary>
    public const int MaxExcerptLength = 2500;

    /// <summary>Line between two excerpts, so the model knows text is missing.</summary>
    public const string Separator = "\n[…]\n";

    // Number words a span may use instead of digits ("binnen eines Monats", "within two weeks").
    private static readonly Dictionary<string, int> s_numberWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ein"] = 1, ["eine"] = 1, ["einen"] = 1, ["einem"] = 1, ["einer"] = 1, ["eines"] = 1, ["a"] = 1, ["an"] = 1, ["one"] = 1,
        ["zwei"] = 2, ["two"] = 2, ["drei"] = 3, ["three"] = 3, ["vier"] = 4, ["four"] = 4, ["fünf"] = 5, ["fuenf"] = 5, ["five"] = 5,
        ["sechs"] = 6, ["six"] = 6, ["sieben"] = 7, ["seven"] = 7, ["acht"] = 8, ["eight"] = 8, ["zehn"] = 10, ["ten"] = 10,
        ["zwölf"] = 12, ["zwoelf"] = 12, ["twelve"] = 12, ["vierzehn"] = 14, ["fourteen"] = 14, ["dreißig"] = 30, ["dreissig"] = 30, ["thirty"] = 30,
    };

    /// <summary>Whether the text has a signal word and a date or a span, so the LLM is asked at all.</summary>
    public static bool HasHints(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return SignalWords().IsMatch(text)
            && (DayMonthNotation.Mentions(text).Any() || Spans(text).Any());
    }

    /// <summary>
    /// The parts of the text around its signal words, ±<see cref="Radius"/> characters each, overlapping parts
    /// joined, in text order and together at most <paramref name="maxLength"/> characters; empty without signal
    /// word. Column padding of the OCR text is collapsed first (<see cref="RecognitionText.Compact"/>).
    /// </summary>
    public static string Excerpts(string text, int maxLength = MaxExcerptLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1);
        var compact = RecognitionText.Compact(text);
        var result = new StringBuilder();
        foreach (var (start, end) in Windows(compact))
        {
            var separator = result.Length == 0 ? string.Empty : Separator;
            var room = maxLength - result.Length - separator.Length;
            if (room <= 0)
            {
                break;
            }

            var length = Math.Min(end - start, room);
            result.Append(separator).Append(Cut(compact, start, length));
            if (length < end - start)
            {
                break;
            }
        }

        return result.ToString();
    }

    /// <summary>Every span the text names ("binnen 14 Tagen", "innerhalb eines Monats", "within 2 weeks"), in text order.</summary>
    public static IEnumerable<RelativeSpan> Spans(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (Match match in SpanPattern().Matches(text))
        {
            var count = match.Groups["count"].Value;
            var amount = int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : s_numberWords.GetValueOrDefault(count);
            var unitWord = match.Groups["unit"].Value.ToLowerInvariant();
            var unit = unitWord.StartsWith("wo", StringComparison.Ordinal) || unitWord.StartsWith("we", StringComparison.Ordinal) ? RelativeUnit.Weeks
                : unitWord.StartsWith("mo", StringComparison.Ordinal) ? RelativeUnit.Months
                : RelativeUnit.Days;
            if (amount >= 1 && SpanOrNull(amount, unit) is { } span)
            {
                yield return span;
            }
        }
    }

    // Too long spans are no deadline (RelativeSpan.MaxDays); the hint is then simply not counted.
    private static RelativeSpan? SpanOrNull(int amount, RelativeUnit unit)
    {
        try
        {
            return new RelativeSpan(amount, unit);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    // The windows around the signal words, joined where they touch or overlap.
    private static List<(int Start, int End)> Windows(string text)
    {
        var windows = new List<(int Start, int End)>();
        foreach (Match match in SignalWords().Matches(text))
        {
            var start = Math.Max(0, match.Index - Radius);
            var end = Math.Min(text.Length, match.Index + match.Length + Radius);
            if (windows.Count > 0 && start <= windows[^1].End)
            {
                windows[^1] = (windows[^1].Start, Math.Max(end, windows[^1].End));
            }
            else
            {
                windows.Add((start, end));
            }
        }

        return windows;
    }

    // Never between the two halves of a character outside the BMP (emoji).
    private static string Cut(string text, int start, int length)
    {
        var end = start + length;
        if (start > 0 && char.IsLowSurrogate(text[start]))
        {
            start++;
        }

        if (end < text.Length && end > start && char.IsLowSurrogate(text[end]))
        {
            end--;
        }

        return text[start..end].Trim();
    }

    // Word stems, so that "fällig", "Fälligkeit", "kündigen", "Kündigungsfrist" all count; umlauts also as
    // "ae" or lost by the OCR. "Termin" only at the end of a word ("Ihr Termin", "Arzttermin", "Ablesetermin"),
    // since "Terminvereinbarung" in a letterhead says nothing.
    [GeneratedRegex(
        @"zahlbar|f(?:ä|ae|a)llig|zahlungsziel|zahlungsfrist|zu zahlen|zahlen sie|(?:ü|ue|u)berweisen sie|bis (?:zum|sp(?:ä|ae|a)testens)|sp(?:ä|ae|a)testens|frist|k(?:ü|ue|u)ndig|termin\b|g(?:ü|ue|u)ltig bis|l(?:ä|ae|a)uft\b[^\n]{0,40}?\bab\b|ablaufdatum|widerspruch|einspruch|einzureichen|einreichen|nachzureichen|vorzulegen|binnen|innerhalb von"
        + @"|\bdue\b|payable|deadline|no later than|expir|valid until|valid through|appointment|\bcancel|objection|appeal|submit|within\s+\S+\s+(?:days?|weeks?|months?)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SignalWords();

    // "14 Tagen", "zwei Wochen", "eines Monats", "30 Kalendertage", "2 weeks"; "Werktage" counts as days.
    [GeneratedRegex(
        @"(?<!\p{L})(?<count>\d{1,4}|ein(?:e[mnrs]?)?|a|an|one|zwei|two|drei|three|vier|four|f(?:ü|ue)nf|five|sechs|six|sieben|seven|acht|eight|zehn|ten|zw(?:ö|oe)lf|twelve|vierzehn|fourteen|drei(?:ß|ss)ig|thirty)\s+(?:kalender|werk|arbeits)?(?<unit>tag(?:e|en)?|woche(?:n)?|monat(?:e|en|s)?|days?|weeks?|months?)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SpanPattern();
}
