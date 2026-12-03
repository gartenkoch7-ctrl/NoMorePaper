namespace NoMorePaper.Domain.Supply;

/// <summary>A span of days, both ends included, e.g. a bill's period from 1 January to 31 December.</summary>
public sealed record BillingPeriod
{
    /// <exception cref="ArgumentException"><paramref name="to"/> is before <paramref name="from"/>.</exception>
    public BillingPeriod(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            throw new ArgumentException("The end is before the start.", nameof(to));
        }

        From = from;
        To = to;
    }

    public DateOnly From { get; }

    /// <summary>The last day, included.</summary>
    public DateOnly To { get; }

    /// <summary>Number of days, both ends included; at least 1.</summary>
    public int Days => To.DayNumber - From.DayNumber + 1;

    /// <summary>
    /// The share of a year, counted per calendar year day by day: each day weighs 1/365, in a leap year 1/366.
    /// A full calendar year is exactly 1, also a leap year. This is how bills prorate a price per year.
    /// </summary>
    public decimal YearFraction()
    {
        var fraction = 0m;
        for (var year = From.Year; year <= To.Year; year++)
        {
            var first = year == From.Year ? From : new DateOnly(year, 1, 1);
            var last = year == To.Year ? To : new DateOnly(year, 12, 31);
            var days = last.DayNumber - first.DayNumber + 1;
            fraction += (decimal)days / (DateTime.IsLeapYear(year) ? 366 : 365);
        }

        return fraction;
    }
}
