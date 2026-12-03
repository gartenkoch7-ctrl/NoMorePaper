using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Contracts.Costs;
using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Application.Contracts;

/// <summary>The cost overview (ADR-0014): all contracts summed by commodity and year. Pure logic.</summary>
public static class CostOverview
{
    /// <summary>
    /// A line per commodity, year and currency, oldest year first, then by commodity. A suggested contract does not
    /// count until it is confirmed; an ended one counts for the years it ran.
    /// </summary>
    public static IReadOnlyList<CostLine> From(IEnumerable<ContractBundle> bundles, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(bundles);
        return [.. bundles
            .Where(bundle => bundle.Contract.State != ContractState.Suggested)
            .SelectMany(bundle => YearCostCalculator.Years(bundle.Contract, bundle.Meter, bundle.Tariffs, bundle.Readings, today)
                .Select(year => (bundle.Contract.Commodity, year)))
            .GroupBy(entry => (entry.Commodity, entry.year.Year, entry.year.Cost.Currency))
            .Select(group => new CostLine(
                group.Key.Commodity,
                group.Key.Year,
                new Money(group.Sum(entry => entry.year.Cost.Value), group.Key.Currency),
                group.Any(entry => entry.year.Estimated)))
            .OrderBy(line => line.Year)
            .ThenBy(line => line.Commodity)
            .ThenBy(line => line.Cost.Currency, StringComparer.Ordinal)];
    }
}
