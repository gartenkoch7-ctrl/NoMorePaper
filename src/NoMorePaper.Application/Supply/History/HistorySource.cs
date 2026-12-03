using NoMorePaper.Application.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Analysis;

namespace NoMorePaper.Application.Supply.History;

/// <summary>
/// The figures of a contract per period, from its meter values and tariffs (ADR-0029). Prices are gross and per the
/// commodity's price unit (ct/kWh, €/m³), so tariffs in MWh or m³ compare with the rest. Immutable; pure logic.
/// </summary>
public sealed class HistorySource
{
    /// <summary>Currency of a contract without tariffs.</summary>
    public const string DefaultCurrency = "EUR";

    /// <summary>Decimal places of a price per unit and per month (as stored, <see cref="PriceComponent.MaxDecimalPlaces"/>).</summary>
    public const int PriceDecimalPlaces = PriceComponent.MaxDecimalPlaces;

    /// <summary>Decimal places of a consumption (as a meter value, <see cref="Reading.MaxDecimalPlaces"/>).</summary>
    public const int ConsumptionDecimalPlaces = Reading.MaxDecimalPlaces;

    private const decimal MonthsPerYear = 12m;

    // Bills prorate a price per day over a 365-day year; the per-month figure is only shown, never charged.
    private const decimal DaysPerYear = 365m;

    private readonly Meter? _meter;
    private readonly List<Tariff> _tariffs;
    private readonly List<Reading> _readings;
    private readonly Dictionary<DateOnly, decimal> _usage;

    public HistorySource(ContractBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        _meter = bundle.Meter;
        PriceUnit = CommodityUnits.PriceUnit(bundle.Contract.Commodity);
        ConsumptionUnit = _meter?.Unit ?? PriceUnit;

        // Prices in another currency than the newest tariff's would not add up; they are left out.
        Currency = bundle.Tariffs.MaxBy(tariff => tariff.ValidFrom)?.Currency ?? DefaultCurrency;
        _tariffs = [.. bundle.Tariffs.Where(tariff => tariff.Currency == Currency)];
        _readings = [.. bundle.Readings.OrderBy(reading => reading.Day)];
        _usage = DailyUsageSeries.From(_readings).ToDictionary(day => day.Day, day => day.Amount);
        var days = _tariffs.Select(tariff => tariff.ValidFrom).Concat(_readings.Select(reading => reading.Day)).ToList();
        FirstDay = days.Count == 0 ? null : days.Min();
    }

    public Unit PriceUnit { get; }

    public Unit ConsumptionUnit { get; }

    public string Currency { get; }

    /// <summary>The first day a price or a meter value is known for; <c>null</c> without any.</summary>
    public DateOnly? FirstDay { get; }

    /// <summary>The figures of <paramref name="period"/>; each is <c>null</c> where the data does not give it.</summary>
    /// <param name="partial">It ends before its natural end: cut short at today or at the contract's last day (<see cref="PeriodFigures.Partial"/>).</param>
    public PeriodFigures Figures(BillingPeriod period, bool partial = false)
    {
        ArgumentNullException.ThrowIfNull(period);
        var latest = LatestTariff(period);
        var consumption = Consumption(period);
        var total = consumption is null ? null : GrossTotal(period);
        var units = consumption is { } amount ? _meter?.ConsumptionIn(amount, PriceUnit) : null;
        var effective = total is { } sum && units is > 0m ? Round(sum / units.Value, PriceDecimalPlaces) : (decimal?)null;
        var cost = total is { } gross ? new Money(Round(gross, TariffPrices.CostDecimalPlaces), Currency) : null;
        return new PeriodFigures(
            period,
            consumption,
            latest is null ? null : WorkingPerPriceUnit(latest),
            latest is null ? null : BasePerMonth(latest),
            effective,
            cost,
            NeedsReview(period, consumption is not null),
            partial);
    }

    /// <summary>Every tariff's working price per the price unit, oldest first; tariffs that cannot be converted are left out.</summary>
    public IReadOnlyList<TariffPrice> PricesByTariff() =>
        [.. _tariffs.OrderBy(tariff => tariff.ValidFrom)
            .Select(tariff => (Tariff: tariff, Price: WorkingPerPriceUnit(tariff)))
            .Where(item => item.Price is not null)
            .Select(item => new TariffPrice(item.Tariff.ValidFrom, item.Price!.Value, item.Tariff.ValidTo))];

    /// <summary>
    /// The contract's target price per the price unit. The contract page shows and asks for it per the meter's unit
    /// (€/m³ for a gas meter, €/MWh for heat counted in MWh), so it is converted like a consumption, the other way round.
    /// </summary>
    /// <returns><c>null</c> without a target, or when the meter's unit cannot be converted (gas without factor).</returns>
    public decimal? TargetPerPriceUnit(decimal? target)
    {
        if (target is not { } perMeterUnit || _meter is null || _meter.Unit == PriceUnit)
        {
            return target;
        }

        return _meter.ConsumptionIn(1m, PriceUnit) is > 0m and var priceUnits
            ? Round(perMeterUnit / priceUnits, PriceDecimalPlaces)
            : null;
    }

    private static decimal Round(decimal value, int decimals) => decimal.Round(value, decimals, MidpointRounding.AwayFromZero);

    // Where two tariffs overlap the one that began last applies, as on the contract page (ContractViews).
    private Tariff? ValidOn(DateOnly day) => _tariffs.Where(tariff => tariff.IsValidOn(day)).MaxBy(tariff => tariff.ValidFrom);

    // The price that applied last in the period: a rise on the 15th shows in that month already.
    private Tariff? LatestTariff(BillingPeriod period)
    {
        for (var day = period.To; day >= period.From; day = day.AddDays(-1))
        {
            if (ValidOn(day) is { } tariff)
            {
                return tariff;
            }
        }

        return null;
    }

    // A price per tariff unit times the tariff units in one price unit, e.g. €/MWh × 0.001 = €/kWh.
    private decimal? WorkingPerPriceUnit(Tariff tariff)
    {
        var perPriceUnit = UnitConversion.Convert(1m, PriceUnit, tariff.Unit, _meter?.KilowattHoursPerCubicMetre);
        return perPriceUnit is { } factor ? Round(tariff.WorkingPrice.Amount * tariff.Prices.GrossFactor * factor, PriceDecimalPlaces) : null;
    }

    private static decimal BasePerMonth(Tariff tariff)
    {
        var gross = tariff.BasePrice.Amount * tariff.Prices.GrossFactor;
        var perMonth = tariff.BasePrice.Basis switch
        {
            PriceBasis.PerDay => gross * DaysPerYear / MonthsPerYear,
            PriceBasis.PerYear => gross / MonthsPerYear,
            _ => gross,
        };
        return Round(perMonth, PriceDecimalPlaces);
    }

    private decimal? Consumption(BillingPeriod period)
    {
        if (_meter is null)
        {
            return null;
        }

        var sum = 0m;
        for (var day = period.From; day <= period.To; day = day.AddDays(1))
        {
            if (!_usage.TryGetValue(day, out var amount))
            {
                return null;
            }

            sum += amount;
        }

        return Round(sum, ConsumptionDecimalPlaces);
    }

    // Like the cost per year (YearCostCalculator): a tariff change closes a segment priced with its own days.
    private decimal? GrossTotal(BillingPeriod period)
    {
        var total = 0m;
        var segmentStart = period.From;
        var segmentTariff = ValidOn(period.From);
        var segmentUsage = 0m;
        for (var day = period.From; day <= period.To; day = day.AddDays(1))
        {
            var tariff = ValidOn(day);
            if (tariff is null)
            {
                return null;
            }

            if (tariff != segmentTariff)
            {
                if (SegmentTotal(segmentTariff!, new BillingPeriod(segmentStart, day.AddDays(-1)), segmentUsage) is not { } part)
                {
                    return null;
                }

                total += part;
                segmentStart = day;
                segmentTariff = tariff;
                segmentUsage = 0m;
            }

            segmentUsage += _usage[day];
        }

        return SegmentTotal(segmentTariff!, new BillingPeriod(segmentStart, period.To), segmentUsage) is { } last ? total + last : null;
    }

    private decimal? SegmentTotal(Tariff tariff, BillingPeriod period, decimal usage) =>
        _meter!.ConsumptionIn(usage, tariff.Unit) is { } units
            ? ((tariff.WorkingPrice.Amount * units) + tariff.BasePrice.ChargeFor(period)) * tariff.Prices.GrossFactor
            : null;

    // A day's consumption comes from the meter values around it, so those count as well as the ones inside.
    private bool NeedsReview(BillingPeriod period, bool usesReadings)
    {
        var tariffs = _tariffs.Any(tariff => tariff.NeedsReview && tariff.ValidFrom <= period.To && (tariff.ValidTo is null || tariff.ValidTo >= period.From));
        if (tariffs || !usesReadings)
        {
            return tariffs;
        }

        var lower = _readings.Where(reading => reading.Day < period.From).Select(reading => reading.Day).DefaultIfEmpty(period.From).Max();
        var upper = _readings.Where(reading => reading.Day >= period.To).Select(reading => reading.Day).DefaultIfEmpty(period.To).Min();
        return _readings.Any(reading => reading.NeedsReview && reading.Day >= lower && reading.Day <= upper);
    }
}
