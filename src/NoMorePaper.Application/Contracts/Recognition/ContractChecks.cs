using System.Text;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// Checks what the local LLM read from a utility document against the text (M6), like
/// <see cref="RecognitionChecks"/> does for the fields: every name, number and day must be written in the text, and
/// prices must be plausible. A value that fails is dropped, the others stay. The model's answer is untrusted data: it
/// can be wrong, or steered by the text. Pure logic.
/// </summary>
public static class ContractChecks
{
    /// <summary>Most meter values taken from one document.</summary>
    public const int MaxMeterValues = 4;

    /// <summary>Highest working price accepted, in euro per unit (water costs a few euro per m³).</summary>
    public const decimal MaxWorkingPrice = 10m;

    /// <summary>Highest base price accepted, in euro per year.</summary>
    public const decimal MaxBasePricePerYear = 20_000m;

    /// <summary>Highest VAT rate accepted, in percent.</summary>
    public const decimal MaxVatPercent = 50m;

    /// <summary>Shortest contract or meter number accepted, in letters and digits.</summary>
    public const int MinNumberLength = 4;

    /// <summary>Names of dropped values; fixed words, safe to log.</summary>
    public const string Provider = "provider";

    public const string ContractNumber = "contract-number";

    public const string MeterNumber = "meter-number";

    public const string Period = "period";

    public const string Consumption = "consumption";

    public const string MeterValueField = "meter-value";

    public const string WorkingPrice = "working-price";

    public const string BasePrice = "base-price";

    public const string PricesFrom = "prices-from";

    public const string OldPrice = "old-price";

    public const string CancelBy = "cancel-by";

    public const string Vat = "vat";

    /// <param name="reading">What the model read.</param>
    /// <param name="text">The full OCR text of the document.</param>
    /// <returns>The values the text backs; and the names of the dropped values, once per value.</returns>
    public static (ContractReading Checked, IReadOnlyList<string> Rejected) Apply(ContractReading reading, string text)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(text);
        var rejected = new List<string>();
        var normalized = new NormalizedText(text);
        var compactText = CompactNumber(text);

        var periodStart = Day(reading.PeriodStart, text);
        var periodEnd = Day(reading.PeriodEnd, text);
        if (reading.PeriodStart is not null || reading.PeriodEnd is not null)
        {
            if (periodStart is null || periodEnd is null || periodEnd < periodStart)
            {
                rejected.Add(Period);
                (periodStart, periodEnd) = (null, null);
            }
        }

        var vat = reading.VatPercent is { } percent && percent is > 0m and < MaxVatPercent && ValueNotation.AppearsIn(percent, text) ? percent : (decimal?)null;
        Drop(reading.VatPercent, vat, Vat, rejected);

        var commodity = reading.Commodity is { } kind && Enum.IsDefined(kind) ? kind : (Commodity?)null;
        var result = new ContractReading(
            Enum.IsDefined(reading.Kind) ? reading.Kind : ContractDocumentKind.Other,
            commodity,
            Keep(reading.Provider, value => value.Length <= UtilityContract.MaxProviderLength && normalized.Mentions(value, 4), Provider, rejected),
            Keep(reading.ContractNumber, value => IsNumberIn(value, UtilityContract.MaxContractNumberLength, compactText), ContractNumber, rejected),
            Keep(reading.MeterNumber, value => IsNumberIn(value, Meter.MaxNumberLength, compactText), MeterNumber, rejected),
            periodStart,
            periodEnd,
            ConsumptionOrNull(reading, commodity, text, rejected),
            null,
            MeterValues(reading.MeterValues, text, rejected),
            Price(reading.WorkingPrice, text, WorkingPrice, rejected),
            Price(reading.BasePrice, text, BasePrice, rejected),
            Checked(reading.PricesFrom, text, PricesFrom, rejected),
            Price(reading.OldWorkingPrice, text, OldPrice, rejected),
            Price(reading.OldBasePrice, text, OldPrice, rejected),
            Checked(reading.CancelBy, text, CancelBy, rejected),
            reading.Gross,
            vat);
        return (result with { ConsumptionUnit = result.Consumption is null ? null : reading.ConsumptionUnit }, rejected.Distinct().ToList());
    }

    /// <summary>A contract or meter number in comparison form: letters and digits only, upper case.</summary>
    public static string CompactNumber(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Where(char.IsLetterOrDigit))
        {
            builder.Append(char.ToUpperInvariant(character));
        }

        return builder.ToString();
    }

    // At least MinNumberLength letters and digits, one of them a digit, and written in the text (spaces lost or added).
    private static bool IsNumberIn(string value, int maxLength, string compactText)
    {
        var compact = CompactNumber(value);
        return value.Length <= maxLength && compact.Length >= MinNumberLength && compact.Any(char.IsAsciiDigit)
            && compactText.Contains(compact, StringComparison.Ordinal);
    }

    private static decimal? ConsumptionOrNull(ContractReading reading, Commodity? commodity, string text, List<string> rejected)
    {
        if (reading.Consumption is not { } value)
        {
            return null;
        }

        var fits = value is > 0m and <= Reading.MaxValue && ValueNotation.AppearsIn(value, text)
            && reading.ConsumptionUnit is { } unit && Enum.IsDefined(unit) && (commodity is null || CommodityUnits.IsAllowed(commodity.Value, unit));
        if (!fits)
        {
            rejected.Add(Consumption);
            return null;
        }

        return value;
    }

    private static List<MeterValue> MeterValues(IReadOnlyList<MeterValue> values, string text, List<string> rejected)
    {
        var kept = new List<MeterValue>();
        foreach (var value in values ?? [])
        {
            var fits = value.Value is >= 0m and <= Reading.MaxValue && decimal.Round(value.Value, Reading.MaxDecimalPlaces) == value.Value
                && ValueNotation.AppearsIn(value.Value, text) && Day(value.Day, text) is not null
                && (value.Unit is null || Enum.IsDefined(value.Unit.Value));
            if (!fits)
            {
                rejected.Add(MeterValueField);
            }
            else if (kept.Count < MaxMeterValues && !kept.Exists(other => other.Day == value.Day))
            {
                kept.Add(value);
            }
        }

        return kept;
    }

    private static PrintedPrice? Price(PrintedPrice? price, string text, string field, List<string> rejected)
    {
        if (price is null)
        {
            return null;
        }

        // Printed as read, or in the other money unit: the model may write "0,3450 €" as 34.5 ct.
        var euros = price.Euros;
        var printed = ValueNotation.AppearsIn(price.Amount, text) || ValueNotation.AppearsIn(price.InCents ? euros : price.Amount * 100m, text);
        var fits = Enum.IsDefined(price.Basis) && price.Amount >= 0m && printed
            && (price.Basis == PriceBasis.PerUnit
                ? field != BasePrice && euros is > 0m and <= MaxWorkingPrice
                : field != WorkingPrice && PerYear(euros, price.Basis) <= MaxBasePricePerYear);
        Drop(price, fits ? price : null, field, rejected);
        return fits ? price : null;
    }

    /// <summary>A base price as a price per year, to compare prices of different periods.</summary>
    public static decimal PerYear(decimal amount, PriceBasis basis) => basis switch
    {
        PriceBasis.PerDay => amount * 365m,
        PriceBasis.PerMonth => amount * 12m,
        PriceBasis.PerYear => amount,
        _ => throw new ArgumentOutOfRangeException(nameof(basis), basis, "A base price is per day, month or year."),
    };

    private static DateOnly? Checked(DateOnly? day, string text, string field, List<string> rejected)
    {
        var kept = Day(day, text);
        Drop(day, kept, field, rejected);
        return kept;
    }

    // Day and month, and the year, written in the text.
    private static DateOnly? Day(DateOnly? day, string text) =>
        day is { } value && DayMonthNotation.AppearsIn(value.Day, value.Month, text) && DateNotation.YearAppearsIn(value.Year, text) ? value : null;

    private static string? Keep(string? value, Func<string, bool> fits, string field, List<string> rejected)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (fits(trimmed))
        {
            return trimmed;
        }

        rejected.Add(field);
        return null;
    }

    private static void Drop<T>(T? read, T? kept, string field, List<string> rejected)
    {
        if (read is not null && kept is null)
        {
            rejected.Add(field);
        }
    }
}
