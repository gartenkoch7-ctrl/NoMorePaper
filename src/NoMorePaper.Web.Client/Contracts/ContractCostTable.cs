using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>
/// The cost overview as a table: a row per commodity, a column per year and a total row (Stitch 22a). Years and
/// rows exist only where there is a cost. Pure logic.
/// </summary>
public sealed record ContractCostTable(IReadOnlyList<int> Years, IReadOnlyList<CostRow> Rows, CostRow Total)
{
    public static ContractCostTable From(IReadOnlyList<ContractCostDto> costs)
    {
        ArgumentNullException.ThrowIfNull(costs);
        var years = costs.Select(cost => cost.Year).Distinct().Order().ToList();
        var rows = costs.Select(cost => cost.Commodity).Distinct().Order()
            .Select(commodity => new CostRow(commodity, [.. years.Select(year => Cell(costs.Where(cost => cost.Commodity == commodity && cost.Year == year)))]))
            .ToList();
        return new ContractCostTable(years, rows, new CostRow(null, [.. years.Select(year => Cell(costs.Where(cost => cost.Year == year)))]));
    }

    /// <summary>The total of a year in <paramref name="currency"/>; <c>null</c> when nothing was booked then.</summary>
    public decimal? TotalIn(int year, string currency)
    {
        var index = Years.ToList().IndexOf(year);
        return index < 0 ? null : Total.Cells[index].Amounts.Where(amount => amount.Currency == currency).Select(amount => (decimal?)amount.Value).FirstOrDefault();
    }

    private static CostCell Cell(IEnumerable<ContractCostDto> lines)
    {
        var list = lines.ToList();
        return new CostCell(
            [.. list.GroupBy(line => line.Cost.Currency).OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new CostAmount(group.Sum(line => line.Cost.Value), group.Key))],
            list.Any(line => line.Estimated));
    }
}
