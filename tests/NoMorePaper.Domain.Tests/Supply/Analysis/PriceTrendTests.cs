using NoMorePaper.Domain.Supply.Analysis;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply.Analysis;

public sealed class PriceTrendTests
{
    [Theory]
    [InlineData("0.30", "0.336", "0.12")]
    [InlineData("0.40", "0.30", "-0.25")]
    [InlineData("0.30", "0.30", "0")]
    [InlineData("3", "4", "0.3333")]
    [InlineData("3", "2", "-0.3333")]
    [InlineData("0.00002", "0.000020001", "0.0001")]
    public void Change_IsRelative_AndRoundedToFourPlaces(string from, string to, string change) =>
        Assert.Equal(Parse(change), PriceTrend.Change(Parse(from), Parse(to)));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Change_FromNothing_HasNoValue(string from) =>
        Assert.Null(PriceTrend.Change(Parse(from), 1m));

    [Fact]
    public void SinceFirst_ComparesTheEarliestWithTheLatest_InAnyOrder()
    {
        PricePoint[] points =
        [
            new(new DateOnly(2026, 1, 1), 0.336m),
            new(new DateOnly(2024, 1, 1), 0.30m),
            new(new DateOnly(2025, 1, 1), 0.28m),
        ];

        Assert.Equal(0.12m, PriceTrend.SinceFirst(points));
        Assert.Null(PriceTrend.SinceFirst([points[0]]));
        Assert.Null(PriceTrend.SinceFirst([]));
        Assert.Throws<ArgumentNullException>(() => PriceTrend.SinceFirst(null!));
    }

    [Fact]
    public void Increases_ListsEveryRiseOverThePriceBefore()
    {
        var p2023 = new PricePoint(new DateOnly(2023, 1, 1), 0m);
        var p2024 = new PricePoint(new DateOnly(2024, 1, 1), 0.30m);
        var p2025 = new PricePoint(new DateOnly(2025, 1, 1), 0.28m);
        var p2026 = new PricePoint(new DateOnly(2026, 1, 1), 0.336m);
        var p2027 = new PricePoint(new DateOnly(2027, 1, 1), 0.336m);

        var steps = PriceTrend.Increases([p2027, p2026, p2025, p2024, p2023]);

        Assert.Equal([new PriceStep(p2025, p2026, 0.2m)], steps);
        Assert.Empty(PriceTrend.Increases([]));
    }

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
