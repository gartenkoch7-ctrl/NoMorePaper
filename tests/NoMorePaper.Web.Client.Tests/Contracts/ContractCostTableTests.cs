using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Contracts;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Contracts;

public sealed class ContractCostTableTests
{
    private static ContractCostDto Line(CommodityDto commodity, int year, decimal amount, bool estimated = false, string currency = "EUR") =>
        new(commodity, year, new MoneyDto(amount, currency), estimated);

    [Fact]
    public void From_MakesARowPerCommodity_AColumnPerYear_AndATotalRow()
    {
        var table = ContractCostTable.From(
            [
                Line(CommodityDto.Gas, 2026, 900m),
                Line(CommodityDto.Electricity, 2025, 600m),
                Line(CommodityDto.Electricity, 2026, 700m, estimated: true),
            ]);

        Assert.Equal([2025, 2026], table.Years);
        Assert.Equal([CommodityDto.Electricity, CommodityDto.Gas], table.Rows.Select(row => row.Commodity));
        Assert.Equal([new CostAmount(600m, "EUR")], table.Rows[0].Cells[0].Amounts);
        Assert.Empty(table.Rows[1].Cells[0].Amounts);
        Assert.Equal((new CostAmount(1600m, "EUR"), true), (table.Total.Cells[1].Amounts.Single(), table.Total.Cells[1].Estimated));
        Assert.False(table.Rows[0].Cells[0].Estimated);
    }

    [Fact]
    public void From_KeepsCurrenciesApart()
    {
        var table = ContractCostTable.From([Line(CommodityDto.Gas, 2026, 100m), Line(CommodityDto.Water, 2026, 5m, currency: "CHF")]);

        Assert.Equal([new CostAmount(5m, "CHF"), new CostAmount(100m, "EUR")], table.Total.Cells[0].Amounts);
        Assert.Equal((100m, 5m, (decimal?)null), (table.TotalIn(2026, "EUR"), table.TotalIn(2026, "CHF")!.Value, table.TotalIn(2026, "USD")));
        Assert.Null(table.TotalIn(2020, "EUR"));
    }

    [Fact]
    public void From_WithoutCosts_IsEmpty()
    {
        var table = ContractCostTable.From([]);

        Assert.Equal((0, 0, 0), (table.Years.Count, table.Rows.Count, table.Total.Cells.Count));
    }
}
