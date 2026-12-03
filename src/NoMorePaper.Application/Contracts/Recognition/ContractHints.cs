using System.Text;
using System.Text.RegularExpressions;
using NoMorePaper.Application.Recognition;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// The filter before the contract stage asks the local LLM (M6, ADR-0029): a text may be a bill, price letter or
/// contract of a utility only when it names a commodity (Strom, Gas, Wasser, Fernwärme …) and a utility term
/// (kWh, m³, Zählerstand, Arbeitspreis, Grundpreis, Preisänderung …). The LLM then reads the head of the text
/// (letterhead, customer number) and the text around those terms (<see cref="Excerpts"/>). Pure logic.
/// </summary>
/// <remarks>
/// "Abschlag" alone is no term: a monthly prepayment notice has no price and no meter value, and every such letter
/// would wait for the model once more. A prepayment plan worth reading names kWh or the prices anyway.
/// </remarks>
public static partial class ContractHints
{
    /// <summary>Characters of the text's start always kept: letterhead, customer and contract number.</summary>
    public const int HeadLength = 600;

    /// <summary>Characters kept before and after each term.</summary>
    public const int Radius = 250;

    /// <summary>Most characters of all excerpts together, separators included.</summary>
    public const int MaxExcerptLength = 3200;

    /// <summary>Line between two excerpts, so the model knows text is missing.</summary>
    public const string Separator = "\n[…]\n";

    /// <summary>Whether the text names a commodity and a utility term, so the LLM is asked at all.</summary>
    public static bool HasHints(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return CommodityWords().IsMatch(text) && UtilityTerms().IsMatch(text);
    }

    /// <summary>
    /// The head of the text and the parts around its terms, ±<see cref="Radius"/> characters each, overlapping parts
    /// joined, in text order and together at most <paramref name="maxLength"/> characters. Column padding of the OCR
    /// text is collapsed first (<see cref="RecognitionText.Compact"/>).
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

    // The head, then the windows around the terms, joined where they touch or overlap.
    private static List<(int Start, int End)> Windows(string text)
    {
        var windows = new List<(int Start, int End)> { (0, Math.Min(text.Length, HeadLength)) };
        foreach (Match match in ExcerptTerms().Matches(text))
        {
            var start = Math.Max(0, match.Index - Radius);
            var end = Math.Min(text.Length, match.Index + match.Length + Radius);
            if (start <= windows[^1].End)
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

    // Umlauts also as "ae" or lost by the OCR. "Gas" and "Wasser" only as words or word starts, since "Gasse" and
    // "Wasserschaden" are common elsewhere.
    [GeneratedRegex(
        @"strom|erdgas|\bgas(?:versorg|liefer|verbrauch|z(?:ä|ae|a)hler|preis|tarif|vertrag|abrechnung)?\b|\b(?:trink)?wasser(?:versorg|verbrauch|z(?:ä|ae|a)hler|abrechnung|geb(?:ü|ue|u)hr|preis)?\b|fernw(?:ä|ae|a)rme|w(?:ä|ae|a)rmeliefer|heizstrom|electricity|natural gas|district heating",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CommodityWords();

    [GeneratedRegex(
        @"\bkwh\b|\bmwh\b|m³|\bm3\b|kubikmeter|z(?:ä|ae|a)hlerstand|z(?:ä|ae|a)hlernummer|z(?:ä|ae|a)hler-?nr|arbeitspreis|verbrauchspreis|grundpreis|grundgeb(?:ü|ue|u)hr|leistungspreis|preis(?:ä|ae|a)nderung|preisanpassung|unit rate|standing charge|meter reading",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UtilityTerms();

    // Where the values of the stage stand: numbers, period, readings, prices and the special cancellation.
    [GeneratedRegex(
        @"vertrags(?:nummer|-?nr|konto)|kunden(?:nummer|-?nr)|z(?:ä|ae|a)hler|abrechnungszeitraum|zeitraum|verbrauch|\bkwh\b|\bmwh\b|m³|\bm3\b|arbeitspreis|verbrauchspreis|grundpreis|grundgeb(?:ü|ue|u)hr|leistungspreis|preis(?:ä|ae|a)nderung|preisanpassung|neue preise|g(?:ü|ue|u)ltig ab|sonderk(?:ü|ue|u)ndig|k(?:ü|ue|u)ndigen|brutto|netto|mwst|umsatzsteuer",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExcerptTerms();
}
