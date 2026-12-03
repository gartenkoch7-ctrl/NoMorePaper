using NoMorePaper.Application.Contracts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Contracts.Costs;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Analysis;

namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>
/// Works out the notes of one contract on one day (M6 track G). Pure: the same contract, settings and day give the same
/// notes, so nothing is stored and nothing can be told twice. Only active contracts have notes. The judgements come
/// from the domain (<see cref="HighUsageDetector"/>, <see cref="PrepaymentCheck"/>); this class only picks the data.
/// </summary>
public static class ContractAlertRules
{
    /// <summary>The reading reminder starts this many days before the billing year ends.</summary>
    public const int ReadingLeadDays = 14;

    /// <summary>A high day counts for this many days after it; older ones are history, not news.</summary>
    public const int HighUsageLookbackDays = 7;

    private const int RatioDecimalPlaces = 4;

    public static IReadOnlyList<ContractAlert> Evaluate(ContractBundle bundle, PriceAlertView? priceAlert, AlertSettings settings, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(settings);
        if (bundle.Contract.State != ContractState.Active)
        {
            return [];
        }

        var alerts = new List<ContractAlert>();
        if (settings.PriceIncrease && priceAlert is { } increase && increase.IsCurrent(today))
        {
            alerts.Add(PriceIncrease(increase));
        }

        if (settings.HighUsage && HighUsage(bundle, settings.HighUsageFactor, today) is { } high)
        {
            alerts.Add(high);
        }

        if (settings.Prepayment && Prepayment(bundle, settings.PrepaymentThreshold, today) is { } prepayment)
        {
            alerts.Add(prepayment);
        }

        if (ReadingDue(bundle, today) is { } reading)
        {
            alerts.Add(reading);
        }

        return alerts;
    }

    private static ContractAlert PriceIncrease(PriceAlertView alert)
    {
        decimal? ratio = alert is { OldWorkingPrice: > 0m, NewWorkingPrice: { } now }
            ? decimal.Round((now - alert.OldWorkingPrice.Value) / alert.OldWorkingPrice.Value, RatioDecimalPlaces, MidpointRounding.AwayFromZero)
            : null;
        return new ContractAlert(AlertKind.PriceIncrease, alert.EffectiveFrom, alert.NewWorkingPrice, alert.OldWorkingPrice, ratio, alert.Currency);
    }

    // The newest high day of the last days: one note, however many days were high.
    private static ContractAlert? HighUsage(ContractBundle bundle, decimal factor, DateOnly today)
    {
        if (bundle.Readings.Count < 2)
        {
            return null;
        }

        var first = today.AddDays(-HighUsageLookbackDays);
        var high = HighUsageDetector.Detect(DailyUsageSeries.From(bundle.Readings), factor)
            .Where(day => day.Day >= first && day.Day <= today)
            .MaxBy(day => day.Day);
        return high is null ? null : new ContractAlert(AlertKind.HighUsage, high.Day, high.Amount, high.Median, high.Ratio, null);
    }

    // The last year with a computed (not estimated) cost is "the last bill": the prepayment is held against it.
    private static ContractAlert? Prepayment(ContractBundle bundle, decimal threshold, DateOnly today)
    {
        var contract = bundle.Contract;
        if (contract.MonthlyPrepayment is not { } prepayment)
        {
            return null;
        }

        var years = YearCostCalculator.Years(contract, bundle.Meter, bundle.Tariffs, bundle.Readings, today);
        var last = years.Where(year => !year.Estimated && year.Year < today.Year).OrderByDescending(year => year.Year).FirstOrDefault();
        if (last is null || last.Cost.Currency != prepayment.Currency)
        {
            return null;
        }

        var start = FirstDay(bundle);
        var from = start is { } day && day.Year == last.Year ? day : new DateOnly(last.Year, 1, 1);
        var assessment = PrepaymentCheck.Assess(prepayment, last.Cost, new BillingPeriod(from, new DateOnly(last.Year, 12, 31)), threshold);
        return assessment is null || assessment.Verdict == PrepaymentVerdict.Fitting
            ? null
            : new ContractAlert(
                assessment.Verdict == PrepaymentVerdict.TooHigh ? AlertKind.PrepaymentTooHigh : AlertKind.PrepaymentTooLow,
                null,
                assessment.YearlyPrepayment.Value,
                assessment.YearlyCost.Value,
                assessment.Deviation,
                assessment.YearlyCost.Currency);
    }

    // Same start as the cost calculation: the term, otherwise the first price or meter value known.
    private static DateOnly? FirstDay(ContractBundle bundle)
    {
        if (bundle.Contract.Term is { } term)
        {
            return term.Start;
        }

        var days = bundle.Tariffs.Select(tariff => tariff.ValidFrom).Concat(bundle.Readings.Select(reading => reading.Day)).ToList();
        return days.Count == 0 ? null : days.Min();
    }

    // The billing year ends on the anniversary of the term's start (31 December without a term). A reading in the lead
    // time before it counts as done.
    private static ContractAlert? ReadingDue(ContractBundle bundle, DateOnly today)
    {
        var due = NextBillingDay(bundle.Contract, today);
        var lead = due.AddDays(-ReadingLeadDays);
        return today < lead || bundle.Readings.Any(reading => reading.Day >= lead)
            ? null
            : new ContractAlert(AlertKind.ReadingDue, due, null, null, null, null);
    }

    private static DateOnly NextBillingDay(UtilityContract contract, DateOnly today)
    {
        if (contract.Term is not { } term)
        {
            return new DateOnly(today.Year, 12, 31);
        }

        var years = Math.Max(1, today.Year - term.Start.Year);
        var day = term.Start.AddYears(years);
        while (day < today)
        {
            day = term.Start.AddYears(++years);
        }

        return day;
    }
}
