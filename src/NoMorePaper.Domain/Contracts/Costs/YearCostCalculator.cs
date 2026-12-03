using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Analysis;

namespace NoMorePaper.Domain.Contracts.Costs;

/// <summary>
/// The cost of a utility contract per calendar year (ADR-0014, ADR-0029). Where the readings give a consumption for
/// every day of the year and a tariff covers every day, it is the tariff's prices times that consumption. Otherwise
/// the monthly prepayment times twelve is taken, scaled to the days the contract ran, and marked estimated. Without
/// either there is no figure for the year. Pure logic.
/// </summary>
public static class YearCostCalculator
{
    /// <summary>The newest years listed: older ones add no use to an overview.</summary>
    public const int MaxYears = 10;

    private const int MonthsPerYear = 12;

    /// <summary>The costs of every year from the start of the contract (or the first data) to <paramref name="today"/>'s year, oldest first.</summary>
    /// <param name="contract">The contract; a suggestion has no costs.</param>
    /// <param name="meter">Its meter; <c>null</c> while it has none.</param>
    /// <param name="tariffs">All its tariffs.</param>
    /// <param name="readings">All readings of its meter.</param>
    /// <param name="today">The day "now" is counted from; its year is the newest.</param>
    public static IReadOnlyList<ContractYearCost> Years(
        UtilityContract contract, Meter? meter, IReadOnlyCollection<Tariff> tariffs, IReadOnlyCollection<Reading> readings, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(tariffs);
        ArgumentNullException.ThrowIfNull(readings);
        if (contract.State == ContractState.Suggested || FirstDay(contract, tariffs, readings) is not { } first)
        {
            return [];
        }

        var lastYear = Math.Min(contract.EndedOn?.Year ?? today.Year, today.Year);
        var usage = readings.Count < 2 ? null : DailyUsageSeries.From(readings).ToDictionary(day => day.Day, day => day.Amount);
        var years = new List<ContractYearCost>();
        for (var year = Math.Max(first.Year, lastYear - MaxYears + 1); year <= lastYear; year++)
        {
            var from = first > new DateOnly(year, 1, 1) ? first : new DateOnly(year, 1, 1);
            var to = contract.EndedOn is { } ended && ended.Year == year ? ended : new DateOnly(year, 12, 31);
            if (to < from)
            {
                continue;
            }

            var period = new BillingPeriod(from, to);
            var cost = Computed(year, period, meter, tariffs, usage) ?? Estimate(year, period, contract);
            if (cost is not null)
            {
                years.Add(cost);
            }
        }

        return years;
    }

    // The start counts from the term; without one, from the first price or meter value known.
    private static DateOnly? FirstDay(UtilityContract contract, IReadOnlyCollection<Tariff> tariffs, IReadOnlyCollection<Reading> readings)
    {
        if (contract.Term is { } term)
        {
            return term.Start;
        }

        var days = tariffs.Select(tariff => tariff.ValidFrom).Concat(readings.Select(reading => reading.Day)).ToList();
        return days.Count == 0 ? null : days.Min();
    }

    // Where two periods overlap the one that began last applies, as for the current price shown on the contract.
    private static Tariff? ValidOn(IReadOnlyCollection<Tariff> tariffs, DateOnly day) =>
        tariffs.Where(tariff => tariff.IsValidOn(day)).MaxBy(tariff => tariff.ValidFrom);

    private static ContractYearCost? Estimate(int year, BillingPeriod period, UtilityContract contract)
    {
        if (contract.MonthlyPrepayment is not { } prepayment)
        {
            return null;
        }

        var amount = decimal.Round(prepayment.Value * MonthsPerYear * period.YearFraction(), TariffPrices.CostDecimalPlaces, MidpointRounding.AwayFromZero);
        return new ContractYearCost(year, new Money(amount, prepayment.Currency), Estimated: true, Consumption: null);
    }

    // Walks the days of the period: a tariff change closes a segment, which is priced with the consumption of its days.
    private static ContractYearCost? Computed(
        int year, BillingPeriod period, Meter? meter, IReadOnlyCollection<Tariff> tariffs, Dictionary<DateOnly, decimal>? usage)
    {
        if (meter is null || usage is null)
        {
            return null;
        }

        var sum = new SegmentSum();
        var segmentStart = period.From;
        var segmentTariff = ValidOn(tariffs, period.From);
        var segmentUsage = 0m;
        for (var day = period.From; day <= period.To; day = day.AddDays(1))
        {
            var tariff = ValidOn(tariffs, day);
            if (tariff is null || !usage.TryGetValue(day, out var amount))
            {
                return null;
            }

            if (tariff != segmentTariff)
            {
                if (!sum.Add(segmentTariff, new BillingPeriod(segmentStart, day.AddDays(-1)), segmentUsage, meter))
                {
                    return null;
                }

                segmentStart = day;
                segmentTariff = tariff;
                segmentUsage = 0m;
            }

            segmentUsage += amount;
        }

        return sum.Add(segmentTariff, new BillingPeriod(segmentStart, period.To), segmentUsage, meter) && sum.Currency is { } currency
            ? new ContractYearCost(year, new Money(sum.Total, currency), Estimated: false, sum.Consumption)
            : null;
    }

    private sealed class SegmentSum
    {
        public decimal Total { get; private set; }

        public decimal Consumption { get; private set; }

        public string? Currency { get; private set; }

        public bool Add(Tariff? tariff, BillingPeriod period, decimal usage, Meter meter)
        {
            if (tariff is null || (Currency is not null && Currency != tariff.Currency) || meter.ConsumptionIn(usage, tariff.Unit) is not { } units)
            {
                return false;
            }

            Currency = tariff.Currency;
            Total += tariff.Prices.Cost(units, period).Value;
            Consumption += usage;
            return true;
        }
    }
}
