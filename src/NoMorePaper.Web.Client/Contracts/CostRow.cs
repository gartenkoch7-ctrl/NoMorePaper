using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>A row of the cost table; <paramref name="Commodity"/> is <c>null</c> for the total row.</summary>
public sealed record CostRow(CommodityDto? Commodity, IReadOnlyList<CostCell> Cells);
