using Microsoft.Extensions.Localization;
using MudBlazor;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>
/// The sentences and names of the history page in the page's language: summary, badge, change per row, accessible
/// name per chart point. Numbers come from <see cref="HistoryFormat"/>, so text, table and chart agree.
/// </summary>
public sealed class HistoryTexts(IStringLocalizer localizer, HistoryFormat format, UtilityHistoryDto history)
{
    private readonly IStringLocalizer _l = localizer ?? throw new ArgumentNullException(nameof(localizer));
    private readonly HistoryFormat _f = format ?? throw new ArgumentNullException(nameof(format));
    private readonly UtilityHistoryDto _h = history ?? throw new ArgumentNullException(nameof(history));

    public string ViewName(HistoryViewDto view) => _l["HistView" + view];

    /// <summary>"Arbeitspreis (ct/kWh)": the figure with its unit, for the chart's name and the change column.</summary>
    public string ViewWithUnit(HistoryViewDto view) => $"{ViewName(view)} ({_f.UnitOf(view)})";

    /// <summary>"Januar 2025, 31,2 ct/kWh, Arbeitspreis" (+ ", zu prüfen"): what a screen reader says on a chart point.</summary>
    public string PointName(HistoryPointDto point, decimal value)
    {
        ArgumentNullException.ThrowIfNull(point);
        var name = _l["HistPointName", _f.Period(point.From), _f.Figure(_h.View, value), _f.UnitOf(_h.View), ViewName(_h.View)].Value;
        return point.NeedsReview ? $"{name}, {_l["HistToReview"]}" : name;
    }

    /// <summary>"Dezember 2026", or "Dezember 2026 (bis 14.12.2026)" for the running period.</summary>
    public string RowPeriod(HistoryPointDto point)
    {
        ArgumentNullException.ThrowIfNull(point);
        var period = _f.Period(point.From);
        return point.Partial ? _l["HistUntil", period, _f.Day(point.To)] : period;
    }

    /// <summary>"Gestiegen (+2,2 %)", "Gleich (0 %)", "Erster Wert"; <c>null</c> without the figure (the cell says "keine Angabe").</summary>
    public string? Change(HistoryPointDto point)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (HistoryFormat.ValueOf(_h.View, point) is null)
        {
            return null;
        }

        return point.Change switch
        {
            null => _l["HistFirst"],
            { Fraction: { } fraction } change => _l["Hist" + change.Direction, _f.Change(fraction)],
            var change => _l["Hist" + change.Direction + "Word"],
        };
    }

    public static string ChangeIcon(HistoryDirectionDto direction) => direction switch
    {
        HistoryDirectionDto.Rose => Icons.Material.Outlined.TrendingUp,
        HistoryDirectionDto.Fell => Icons.Material.Outlined.TrendingDown,
        _ => Icons.Material.Outlined.TrendingFlat,
    };

    /// <summary>The badge over the summary: "Preiserhöhung", "Verbrauch gesunken" …</summary>
    public string Badge(HistoryDirectionDto direction) =>
        _l[(_h.View == HistoryViewDto.Consumption ? "HistBadgeConsumption" : "HistBadgePrice") + direction];

    /// <summary>"Der Arbeitspreis stieg von 27,8 ct/kWh im Januar 2024 auf 31,2 ct/kWh im Januar 2026, das sind +12 %."</summary>
    public string Summary(HistorySummaryDto summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var subject = _l["HistSubject" + _h.View];
        var first = WithUnit(summary.FirstValue);
        var last = WithUnit(summary.LastValue);
        var sentence = summary.Change switch
        {
            { Direction: HistoryDirectionDto.Same } => _l["HistSummarySame", subject, _f.Period(summary.FirstFrom), _f.Period(summary.LastFrom), last],
            { Fraction: { } fraction } change => _l[
                "HistSummary" + change.Direction, subject, first, In(summary.FirstFrom), last, In(summary.LastFrom), _f.Change(fraction)],
            _ => _l["HistSummaryRoseNoPercent", subject, first, In(summary.FirstFrom), last, In(summary.LastFrom)],
        };
        return summary.Total is { } total
            ? $"{sentence} {_l[_h.Step == HistoryStepDto.Year ? "HistTotalYears" : "HistTotalMonths", WithUnit(total), summary.Count]}"
            : sentence.Value;
    }

    /// <summary>The comparison with the target price and with earlier tariffs, one sentence each.</summary>
    public IReadOnlyList<string> Comparison()
    {
        var comparison = _h.Comparison;
        return [Target(comparison), .. Tariffs(comparison)];
    }

    /// <summary>The chart's accessible name: figure, unit, number of points and the period they cover.</summary>
    public string ChartName(int count, DateOnly from, DateOnly to) =>
        _l["HistChartLabel", ViewName(_h.View), _f.UnitOf(_h.View), count, _f.Period(from), _f.Period(to)];

    private string WithUnit(decimal value) => $"{_f.Figure(_h.View, value)} {_f.UnitOf(_h.View)}";

    private string Price(decimal value) => $"{_f.Price(value)} {_f.PriceUnit}";

    private string In(DateOnly from) => _l[_h.Step == HistoryStepDto.Year ? "HistInYear" : "HistInMonth", _f.Period(from)];

    private string Target(HistoryComparisonDto comparison)
    {
        if (comparison.TargetPrice is not { } target)
        {
            return _l[comparison.TargetNotComparable ? "HistTargetNoFactor" : "HistNoTarget"];
        }

        if (comparison is not { ComparedPrice: { } compared, AgainstTarget: { } against })
        {
            return _l["HistTargetNoPrice", Price(target)];
        }

        var kind = _l[comparison.ComparedIsEffective ? "HistComparedEffective" : "HistComparedWorking"];
        return against switch
        {
            { Direction: HistoryDirectionDto.Same } => _l["HistTargetSame", kind, Price(compared)],
            { Fraction: { } fraction, Direction: var direction } => _l[
                direction == HistoryDirectionDto.Rose ? "HistTargetAbove" : "HistTargetBelow", kind, Price(compared), _f.ChangeSize(fraction), Price(target)],
            _ => _l["HistTargetAboveNoPercent", kind, Price(compared), string.Empty, Price(target)],
        };
    }

    private IEnumerable<string> Tariffs(HistoryComparisonDto comparison)
    {
        if (comparison.Current is not { } current)
        {
            yield return _l["HistNoTariff"];
            yield break;
        }

        if (comparison is not { Previous: { } previous, SincePrevious: { } sincePrevious })
        {
            yield return _l["HistOneTariff", _f.Day(current.ValidFrom), Price(current.WorkingPrice)];
            yield break;
        }

        yield return Against("HistTariffPrevious", previous, current, sincePrevious);
        if (comparison is { First: { } first, SinceFirst: { } sinceFirst })
        {
            yield return Against("HistTariffFirst", first, current, sinceFirst);
        }
    }

    private string Against(string which, TariffPriceDto earlier, TariffPriceDto current, HistoryChangeDto change)
    {
        var key = change switch
        {
            { Direction: HistoryDirectionDto.Same } => "HistAgainstSame",
            { Fraction: null } => "HistAgainstRoseNoPercent",
            _ => "HistAgainst" + change.Direction,
        };
        var percent = change.Fraction is { } fraction ? _f.Change(fraction) : string.Empty;
        return _l[key, _l[which], _f.Day(earlier.ValidFrom), Price(earlier.WorkingPrice), Price(current.WorkingPrice), percent];
    }
}
