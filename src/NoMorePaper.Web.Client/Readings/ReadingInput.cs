using System.Globalization;
using System.Text.RegularExpressions;

namespace NoMorePaper.Web.Client.Readings;

/// <summary>
/// Reads a meter value typed by hand, in the number format of the page's language ("12.874,5" in German,
/// "12,874.5" in English). Pure logic; the server checks the same limits again.
/// </summary>
public static class ReadingInput
{
    /// <summary>Largest value the field takes; a meter has at most nine digits before the point.</summary>
    public const decimal Largest = 999_999_999.999m;

    public const int DecimalPlaces = 3;

    /// <returns><c>true</c> for a number from 0 with at most three decimal places; no sign, no unit, no exponent.</returns>
    public static bool TryParse(string? text, IFormatProvider culture, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        // AllowThousands accepts a group separator anywhere ("4711.5" would become 47115), so only real groups of three pass.
        var format = NumberFormatInfo.GetInstance(culture);
        if (text.Contains(format.NumberGroupSeparator, StringComparison.Ordinal) && !Grouped(format).IsMatch(text.Trim()))
        {
            return false;
        }

        const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands;
        return decimal.TryParse(text.Trim(), styles, culture, out value)
            && value is >= 0 and <= Largest
            && decimal.Round(value, DecimalPlaces) == value;
    }

    private static Regex Grouped(NumberFormatInfo format) =>
        new($"^\\d{{1,3}}({Regex.Escape(format.NumberGroupSeparator)}\\d{{3}})+({Regex.Escape(format.NumberDecimalSeparator)}\\d+)?$", RegexOptions.None, TimeSpan.FromSeconds(1));

    /// <summary>The value as the page shows it: the language's grouping, no trailing zeros, at most three decimals.</summary>
    public static string Format(decimal value, IFormatProvider culture) => value.ToString("#,0.###", culture);
}
