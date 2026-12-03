using System.Globalization;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>
/// The numbers of one history as the page writes them, in the page's language. The chart, the table and the summary all
/// format through here, so they always show the same digits. Units stay out of the numbers; the column heads and the
/// accessible names carry them. Pure logic.
/// </summary>
public sealed class HistoryFormat(UtilityHistoryDto history, CultureInfo culture)
{
    private const decimal CentsPerEuro = 100m;

    private const decimal Percent = 100m;

    private readonly UtilityHistoryDto _history = history ?? throw new ArgumentNullException(nameof(history));

    public CultureInfo Culture { get; } = culture ?? throw new ArgumentNullException(nameof(culture));

    /// <summary>Euro prices per kWh are written in cents, as bills print them ("31,2 ct/kWh").</summary>
    public bool CentPrices => _history is { Currency: "EUR", PriceUnit: UnitDto.KilowattHour };

    public string CurrencySymbol => _history.Currency == "EUR" ? "€" : _history.Currency;

    /// <summary>"ct/kWh", or e.g. "€/m³".</summary>
    public string PriceUnit => CentPrices ? "ct/kWh" : $"{CurrencySymbol}/{UnitSymbol(_history.PriceUnit)}";

    /// <summary>The meter's unit, e.g. "kWh".</summary>
    public string ConsumptionUnit => UnitSymbol(_history.ConsumptionUnit);

    public static string UnitSymbol(UnitDto unit) => unit switch
    {
        UnitDto.KilowattHour => "kWh",
        UnitDto.CubicMetre => "m³",
        _ => "MWh",
    };

    /// <summary>A price per unit: "27,8" (cents, one or two decimals) or "2,15" (euros, two to four decimals).</summary>
    public string Price(decimal value) => CentPrices
        ? (value * CentsPerEuro).ToString("#,##0.0#", Culture)
        : value.ToString("#,##0.00##", Culture);

    /// <summary>A base price per month or a cost: "12,90".</summary>
    public string Money(decimal value) => value.ToString("N2", Culture);

    /// <summary>A consumption: "2.500" or "12,5".</summary>
    public string Consumption(decimal value) => value.ToString("#,##0.##", Culture);

    /// <summary>The unit of the figure of <paramref name="view"/>.</summary>
    public string UnitOf(HistoryViewDto view) => view == HistoryViewDto.Consumption ? ConsumptionUnit : PriceUnit;

    /// <summary>
    /// The figure of <paramref name="view"/> of a point as chart, change and summary use it; <c>null</c> without it. The
    /// cut-short period (today or the contract end) has no consumption or effective price here (only some days of it, see <see cref="HistoryPointDto.Partial"/>).
    /// </summary>
    public static decimal? ValueOf(HistoryViewDto view, HistoryPointDto point)
    {
        ArgumentNullException.ThrowIfNull(point);
        return view switch
        {
            HistoryViewDto.WorkingPrice => point.WorkingPrice,
            HistoryViewDto.EffectivePrice => point.Partial ? null : point.EffectivePrice,
            _ => point.Partial ? null : point.Consumption,
        };
    }

    /// <summary>A figure of <paramref name="view"/> as the table and the chart write it.</summary>
    public string Figure(HistoryViewDto view, decimal value) => view == HistoryViewDto.Consumption ? Consumption(value) : Price(value);

    /// <summary>"+2,2 %", "-1,5 %" or "0 %": rounded to 0.1 % like the direction word (Application HistoryChange).</summary>
    public string Change(decimal fraction)
    {
        var rounded = decimal.Round(fraction * Percent, 1, MidpointRounding.AwayFromZero);
        var space = Culture.NumberFormat.PercentPositivePattern == 0 ? " " : string.Empty;
        return rounded.ToString("+#,##0.#;-#,##0.#;0", Culture) + space + "%";
    }

    /// <summary>The same without sign, for sentences that say "above" or "below": "11,4 %".</summary>
    public string ChangeSize(decimal fraction) => Change(Math.Abs(fraction)).TrimStart('+');

    /// <summary>"Januar 2024", or "2024" for a year.</summary>
    public string Period(DateOnly from) => _history.Step == HistoryStepDto.Year
        ? from.Year.ToString(CultureInfo.InvariantCulture)
        : from.ToString("MMMM yyyy", Culture);

    /// <summary>The short label under the chart's x axis: "Jan 24", or "2024" for a year.</summary>
    public string AxisLabel(DateOnly from) => _history.Step == HistoryStepDto.Year
        ? from.Year.ToString(CultureInfo.InvariantCulture)
        : from.ToString("MMM yy", Culture);

    public string Day(DateOnly day) => day.ToString("d", Culture);
}
