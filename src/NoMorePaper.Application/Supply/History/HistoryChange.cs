using NoMorePaper.Domain.Supply.Analysis;

namespace NoMorePaper.Application.Supply.History;

/// <summary>A change from one figure to another, with the word it is said in.</summary>
/// <param name="Fraction">Relative change, e.g. 0.12 for +12 %, four decimal places (<see cref="PriceTrend.Change"/>); <c>null</c> from 0.</param>
/// <param name="Direction">Where it went, as the page shows it (<see cref="Between"/>).</param>
public sealed record HistoryChange(decimal? Fraction, HistoryDirection Direction)
{
    /// <summary>Decimal places of a percentage on the page: "+2,2 %".</summary>
    public const int PercentDecimalPlaces = 1;

    private const decimal Percent = 100m;

    /// <summary>
    /// The change from <paramref name="from"/> to <paramref name="to"/>. The word follows the percentage as the page rounds
    /// it, so "Gleich" never stands next to "+0,1 %" and "Gestiegen" never next to "0 %".
    /// </summary>
    public static HistoryChange Between(decimal from, decimal to)
    {
        var fraction = PriceTrend.Change(from, to);
        var sign = fraction is { } value
            ? Math.Sign(decimal.Round(value * Percent, PercentDecimalPlaces, MidpointRounding.AwayFromZero))
            : Math.Sign(to - from);
        var direction = sign switch
        {
            > 0 => HistoryDirection.Rose,
            < 0 => HistoryDirection.Fell,
            _ => HistoryDirection.Same,
        };
        return new HistoryChange(fraction, direction);
    }
}
