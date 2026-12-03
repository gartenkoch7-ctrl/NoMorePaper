using System.Globalization;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Supply.Alerts;

/// <summary>
/// The form of the note settings: three switches and two numbers kept as the person typed them. The numbers are read in the
/// page's language ("1,5" or "1.5"); a value the server would refuse is refused here first, with the field named.
/// </summary>
public sealed class AlertSettingsForm
{
    public const decimal MaxFactor = 100m;

    public const decimal MaxPercent = 500m;

    public bool PriceIncrease { get; set; } = true;

    public bool HighUsage { get; set; } = true;

    public bool Prepayment { get; set; } = true;

    public string Factor { get; set; } = string.Empty;

    public string Percent { get; set; } = string.Empty;

    public static AlertSettingsForm From(AlertSettingsDto settings, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(culture);
        return new AlertSettingsForm
        {
            PriceIncrease = settings.PriceIncrease,
            HighUsage = settings.HighUsage,
            Prepayment = settings.Prepayment,
            Factor = settings.HighUsageFactor.ToString("0.##", culture),
            Percent = settings.PrepaymentPercent.ToString("0", culture),
        };
    }

    /// <param name="settings">The setting when both numbers are valid.</param>
    /// <param name="badField">Otherwise <c>"factor"</c> or <c>"percent"</c>, the first field that is wrong.</param>
    public bool TryBuild(out AlertSettingsDto? settings, out string? badField)
    {
        settings = null;
        if (!TryNumber(Factor, out var factor) || factor is <= 1m or > MaxFactor || decimal.Round(factor, 2) != factor)
        {
            badField = "factor";
            return false;
        }

        if (!TryNumber(Percent, out var percent) || percent is <= 0m or > MaxPercent || decimal.Round(percent) != percent)
        {
            badField = "percent";
            return false;
        }

        badField = null;
        settings = new AlertSettingsDto(PriceIncrease, HighUsage, Prepayment, factor, percent);
        return true;
    }

    // Both separators are accepted: the keyboard of a household may not match the page's language. No grouping.
    private static bool TryNumber(string text, out decimal value) =>
        decimal.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
}
