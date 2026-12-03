using System.Globalization;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// Whether a number the model read stands in the text: a price, a consumption or a meter value. Unlike an amount of
/// money (<see cref="Application.Recognition.AmountNotation"/>) such numbers have up to six decimal places and are often
/// printed with trailing zeros (<c>0,3120</c>, <c>31,20</c>) or as bare whole numbers (meter value <c>45231</c>). Found
/// in German or English notation, with or without thousands separators, never as part of a longer number. Pure logic.
/// </summary>
public static class ValueNotation
{
    /// <summary>Most decimal places a printed value is looked for with.</summary>
    public const int MaxDecimalPlaces = 6;

    private const char NoBreakSpace = (char)0xA0;

    private static readonly string[] s_germanGroups = ["", ".", NoBreakSpace.ToString()];
    private static readonly string[] s_englishGroups = ["", ","];

    /// <summary>Whether <paramref name="value"/> (its absolute value) is written in <paramref name="text"/>.</summary>
    public static bool AppearsIn(decimal value, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var absolute = Math.Abs(value);
        if (decimal.Round(absolute, MaxDecimalPlaces) != absolute)
        {
            return false;
        }

        return Notations(absolute).Distinct(StringComparer.Ordinal).Any(notation => OccursAlone(text, notation));
    }

    private static IEnumerable<string> Notations(decimal value)
    {
        var whole = decimal.Truncate(value);
        var digits = whole.ToString(CultureInfo.InvariantCulture);
        var fraction = (value - whole).ToString("0.######", CultureInfo.InvariantCulture);
        var places = fraction.Length > 2 ? fraction.Length - 2 : 0;
        var decimals = places == 0 ? string.Empty : fraction[2..];
        for (var width = places; width <= MaxDecimalPlaces; width++)
        {
            var padded = decimals.PadRight(width, '0');
            foreach (var separator in s_germanGroups)
            {
                yield return width == 0 ? Group(digits, separator) : Group(digits, separator) + "," + padded;
            }

            foreach (var separator in s_englishGroups)
            {
                yield return width == 0 ? Group(digits, separator) : Group(digits, separator) + "." + padded;
            }
        }
    }

    private static string Group(string digits, string separator)
    {
        if (separator.Length == 0 || digits.Length <= 3)
        {
            return digits;
        }

        var first = digits.Length % 3 == 0 ? 3 : digits.Length % 3;
        var groups = new List<string> { digits[..first] };
        for (var start = first; start < digits.Length; start += 3)
        {
            groups.Add(digits.Substring(start, 3));
        }

        return string.Join(separator, groups);
    }

    // Not part of a longer number: "31,2" must not match inside "131,2" or "31,25", and "250" not in "3.250". A
    // separator next to digits continues the number, a space does not ("3 250" is mostly two numbers).
    private static bool OccursAlone(string text, string notation)
    {
        for (var index = text.IndexOf(notation, StringComparison.Ordinal); index >= 0;
            index = text.IndexOf(notation, index + 1, StringComparison.Ordinal))
        {
            var end = index + notation.Length;
            var before = index > 0 && (char.IsAsciiDigit(text[index - 1])
                || (text[index - 1] is '.' or ',' or NoBreakSpace && index > 1 && char.IsAsciiDigit(text[index - 2])));
            var after = end < text.Length && (char.IsAsciiDigit(text[end])
                || (text[end] is '.' or ',' or NoBreakSpace && end + 1 < text.Length && char.IsAsciiDigit(text[end + 1])));
            if (!before && !after)
            {
                return true;
            }
        }

        return false;
    }
}
