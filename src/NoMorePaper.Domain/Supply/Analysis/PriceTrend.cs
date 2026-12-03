namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>
/// How prices developed (ADR-0029, history): the change since the first price ("+12 % seit 2024") and every rise
/// over the price before. Changes are fractions (0.12 = +12 %) rounded to four decimal places.
/// </summary>
public static class PriceTrend
{
    /// <summary>Decimal places of a relative change: 0.1234 = +12.34 %.</summary>
    public const int ChangeDecimalPlaces = 4;

    /// <summary>The relative change from <paramref name="from"/> to <paramref name="to"/>, rounded half away from zero.</summary>
    /// <returns><c>null</c> when <paramref name="from"/> is 0 or less: there is no relative change from nothing.</returns>
    public static decimal? Change(decimal from, decimal to) =>
        from <= 0m ? null : decimal.Round((to - from) / from, ChangeDecimalPlaces, MidpointRounding.AwayFromZero);

    /// <summary>The change from the earliest to the latest price (ordered by day).</summary>
    /// <returns><c>null</c> with fewer than two prices or an earliest price of 0.</returns>
    public static decimal? SinceFirst(IEnumerable<PricePoint> points)
    {
        var ordered = Ordered(points);
        return ordered.Count < 2 ? null : Change(ordered[0].Price, ordered[^1].Price);
    }

    /// <summary>
    /// Every price that is higher than the one before it (ordered by day), with its change; a rise from 0 has no
    /// relative change and is left out.
    /// </summary>
    public static IReadOnlyList<PriceStep> Increases(IEnumerable<PricePoint> points)
    {
        var ordered = Ordered(points);
        var steps = new List<PriceStep>();
        for (var i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].Price > ordered[i - 1].Price && Change(ordered[i - 1].Price, ordered[i].Price) is { } change)
            {
                steps.Add(new PriceStep(ordered[i - 1], ordered[i], change));
            }
        }

        return steps;
    }

    private static List<PricePoint> Ordered(IEnumerable<PricePoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        // OrderBy is stable: prices of the same day keep their order.
        return [.. points.OrderBy(point => point.From)];
    }
}
