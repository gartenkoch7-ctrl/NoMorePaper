using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.History;

/// <summary>Which periods a history shows: calendar months, or calendar years when "All" spans too many months. Pure logic.</summary>
public static class HistoryPeriods
{
    /// <summary>Most months shown one by one; beyond that "All" shows years (the chart and the table stay readable).</summary>
    public const int MaxMonths = 36;

    private const int MonthsInTwelveMonths = 12;

    /// <summary>The periods of <paramref name="range"/>, oldest first, each cut off at today and at the contract's last day.</summary>
    /// <param name="firstDay">The first day any price or meter value is known for; <c>null</c> without any.</param>
    /// <param name="lastDay">Today, or the contract's last day when it ended before.</param>
    public static (HistoryStep Step, IReadOnlyList<BillingPeriod> Periods) For(HistoryRange range, DateOnly? firstDay, DateOnly lastDay)
    {
        if (firstDay is not { } first || lastDay < first)
        {
            return (HistoryStep.Month, []);
        }

        var firstMonth = MonthOf(first);
        var lastMonth = MonthOf(lastDay);
        var rangeStart = range switch
        {
            HistoryRange.TwelveMonths => lastMonth.AddMonths(1 - MonthsInTwelveMonths),
            HistoryRange.ThreeYears => lastMonth.AddMonths(1 - MaxMonths),
            HistoryRange.All => firstMonth,
            _ => throw new ArgumentOutOfRangeException(nameof(range), range, "Unknown range."),
        };
        var start = rangeStart > firstMonth ? rangeStart : firstMonth;
        if (range == HistoryRange.All && MonthsBetween(start, lastMonth) > MaxMonths)
        {
            return (HistoryStep.Year, Years(start.Year, lastDay));
        }

        var months = new List<BillingPeriod>();
        for (var month = start; month <= lastMonth; month = month.AddMonths(1))
        {
            var end = month.AddMonths(1).AddDays(-1);
            months.Add(new BillingPeriod(month, end < lastDay ? end : lastDay));
        }

        return (HistoryStep.Month, months);
    }

    private static List<BillingPeriod> Years(int firstYear, DateOnly lastDay)
    {
        var years = new List<BillingPeriod>();
        for (var year = firstYear; year <= lastDay.Year; year++)
        {
            var end = new DateOnly(year, 12, 31);
            years.Add(new BillingPeriod(new DateOnly(year, 1, 1), end < lastDay ? end : lastDay));
        }

        return years;
    }

    private static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    private static int MonthsBetween(DateOnly first, DateOnly last) => ((last.Year - first.Year) * 12) + last.Month - first.Month + 1;
}
