using NoMorePaper.Web.Client.Supply.History;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Supply.History;

public sealed class ChartGeometryTests
{
    [Fact]
    public void TheGrid_HasRoundStepsAroundTheValues()
    {
        Assert.Equal([0.27m, 0.28m, 0.29m, 0.30m, 0.31m, 0.32m], ChartGeometry.Ticks([0.278m, 0.312m]));
        Assert.Equal([0m, 1000m, 2000m, 3000m], ChartGeometry.Ticks([250m, 2500m]));
        Assert.Equal([200m, 250m, 300m, 350m], ChartGeometry.Ticks([210m, 340m]));
    }

    [Fact]
    public void TheGrid_NeverGoesBelowZero_WhenNoValueDoes() =>
        Assert.Equal(0m, ChartGeometry.Ticks([0m, 0m])[0]);

    [Fact]
    public void AFlatLine_GetsRoomAboveAndBelow()
    {
        var ticks = ChartGeometry.Ticks([10m, 10m]);

        Assert.True(ticks[0] < 10m);
        Assert.True(ticks[^1] > 10m);
    }

    [Fact]
    public void HigherValues_AreHigherUp_AndEveryPointIsInsideThePlot()
    {
        var layout = ChartGeometry.For([0.278m, 0.30m, 0.312m]);

        Assert.Equal(3, layout.Spots.Count);
        Assert.True(layout.Spots[0].Y > layout.Spots[1].Y);
        Assert.True(layout.Spots[1].Y > layout.Spots[2].Y);
        Assert.All(layout.Spots, spot =>
        {
            Assert.InRange(spot.Y, layout.PlotTop, layout.PlotBottom);
            Assert.InRange(spot.X, layout.PlotLeft, layout.PlotRight);
        });
        Assert.StartsWith("M ", layout.Path, StringComparison.Ordinal);
        Assert.Equal(2, layout.Path.Split(" L ").Length - 1);
    }

    [Fact]
    public void ManyPoints_MakeTheChartWider_SoEveryValueLabelFits()
    {
        var layout = ChartGeometry.For([.. Enumerable.Range(1, 36).Select(i => (decimal)i)]);

        Assert.True(layout.Spots[1].X - layout.Spots[0].X >= ChartGeometry.MinSpacing);
        Assert.True(layout.Width >= 36 * ChartGeometry.MinSpacing);
    }

    [Fact]
    public void AFewPoints_AreSpreadOverTheUsualWidth()
    {
        var layout = ChartGeometry.For([1m, 2m]);

        Assert.Equal(ChartGeometry.Left + ChartGeometry.MinPlotWidth, layout.PlotRight);
    }

    [Fact]
    public void APeriodWithoutValue_IsAGap_AndTheLineIsBrokenThere()
    {
        // January, February, then June: three empty months in between.
        var layout = ChartGeometry.For([1m, 2m, 3m], [0, 1, 5]);

        var spacing = layout.Spots[1].X - layout.Spots[0].X;
        Assert.Equal(spacing * 4, layout.Spots[2].X - layout.Spots[1].X, 0.2);
        Assert.Equal(1, layout.Path.Split(" L ").Length - 1);
        Assert.Equal(2, layout.Path.Split("M ", StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.InRange(layout.Spots[2].X, layout.PlotLeft, layout.PlotRight);
    }

    [Fact]
    public void Slots_AreCountedFromTheFirstPoint()
    {
        var shifted = ChartGeometry.For([1m, 2m], [24300, 24301]);

        Assert.Equal(ChartGeometry.For([1m, 2m]).Spots, shifted.Spots);
    }

    [Fact]
    public void ThereIsOneSlotPerValue() =>
        Assert.Throws<ArgumentException>(() => ChartGeometry.For([1m, 2m], [0]));

    [Fact]
    public void WithoutValues_ThereIsNothingToDraw()
    {
        var layout = ChartGeometry.For([]);

        Assert.Empty(layout.Spots);
        Assert.Empty(layout.Ticks);
        Assert.Equal(string.Empty, layout.Path);
    }
}
