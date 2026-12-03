using System.Globalization;
using System.Text.RegularExpressions;

namespace NoMorePaper.Domain.Supply.Readings;

/// <summary>
/// Picks the meter value out of the text the OCR found in a meter photo. It only ever makes a <b>proposal</b>: a
/// dial or a seven-segment display is hard to read for OCR, so the person checks it before anything is stored.
/// Pure logic on text; the OCR runs elsewhere.
/// </summary>
public static partial class MeterPhotoReader
{
    private const int MinimumDigits = 3;
    private const int MaximumDigits = 9;

    /// <param name="text">The OCR text of the photo.</param>
    /// <param name="lastValue">The meter's latest stored value, to prefer a candidate that continues it; <c>null</c> when none.</param>
    /// <returns>The proposed value, or <c>null</c> when the text holds no candidate.</returns>
    public static decimal? Propose(string? text, decimal? lastValue)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var candidates = new List<(decimal Value, int Digits)>();
        foreach (Match match in Candidate().Matches(text))
        {
            var whole = match.Groups["whole"].Value;
            if (whole.Length is < MinimumDigits or > MaximumDigits)
            {
                continue;
            }

            var fraction = match.Groups["fraction"].Value;
            var literal = fraction.Length == 0 ? whole : whole + "." + fraction;
            if (decimal.TryParse(literal, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value <= Reading.MaxValue)
            {
                candidates.Add((value, whole.Length));
            }
        }

        // A year such as 2025 printed next to the display is no meter value, unless it is all there is.
        var withoutYears = candidates.Where(found => !LooksLikeYear(found.Value)).ToList();
        if (withoutYears.Count > 0)
        {
            candidates = withoutYears;
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        if (lastValue is { } last)
        {
            var continuing = candidates.Where(found => found.Value >= last).OrderBy(found => found.Value - last).ToList();
            if (continuing.Count > 0)
            {
                return continuing[0].Value;
            }
        }

        // The longest run of digits is the display, not a label or a date.
        return candidates.OrderByDescending(found => found.Digits).First().Value;
    }

    private static bool LooksLikeYear(decimal value) => value == decimal.Truncate(value) && value is >= 1990m and <= 2100m;

    // Digits with an optional fraction after a comma or point; thousand separators are not expected on a meter display.
    [GeneratedRegex(@"(?<![\d.,])(?<whole>\d+)(?:[.,](?<fraction>\d{1,3}))?(?![\d])")]
    private static partial Regex Candidate();
}
