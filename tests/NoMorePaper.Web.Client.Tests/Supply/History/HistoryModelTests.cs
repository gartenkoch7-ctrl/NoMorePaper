using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Supply.History;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Supply.History;

public sealed class HistoryModelTests
{
    [Theory]
    [InlineData(HistoryViewDto.WorkingPrice)]
    [InlineData(HistoryViewDto.EffectivePrice)]
    [InlineData(HistoryViewDto.Consumption)]
    public void EveryChartPoint_ShowsTheDigitsOfItsTableRow(HistoryViewDto view)
    {
        var model = Model(HistorySample.Electricity(view));

        Assert.NotEmpty(model.Points);
        Assert.All(model.Points, point =>
        {
            var row = model.Rows[point.Row];
            Assert.Equal(HistoryModel.CellOf(row, view), point.Value);
            Assert.StartsWith(row.Period + ", " + point.Value + " ", point.Name, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void TheRows_HaveEveryCellWritten()
    {
        var model = Model(HistorySample.Electricity());

        Assert.Equal(3, model.Rows.Count);
        var first = model.Rows[0];
        Assert.Equal(("Januar 2025", "27,8", "12,90", "250"), (first.Period, first.WorkingPrice, first.BasePrice, first.Consumption));
        Assert.Equal("Erster Wert", first.Change);
        Assert.Null(first.Direction);
        Assert.Equal(("Gestiegen (+7,9 %)", HistoryDirectionDto.Rose), (model.Rows[1].Change, model.Rows[1].Direction));
        Assert.Null(model.Rows[1].Consumption);
        Assert.Null(model.Rows[1].Cost);
        Assert.True(model.Rows[2].NeedsReview);
    }

    [Fact]
    public void AMonthWithoutTheFigure_LeavesAGapInTheSlots_AndKeepsItsRow()
    {
        var model = Model(HistorySample.Electricity(HistoryViewDto.Consumption));

        // January and March have a consumption, February has not: two points, two slots apart.
        Assert.Equal([0, 2], model.Points.Select(point => point.Slot - model.Points[0].Slot));
        Assert.Equal([0, 2], model.Points.Select(point => point.Row));
        Assert.Equal(3, model.Rows.Count);
    }

    [Fact]
    public void WithYears_TheSlotIsTheYear()
    {
        var sample = HistorySample.Electricity();
        var first = sample.Points[0] with { From = new DateOnly(2021, 1, 1), To = new DateOnly(2021, 12, 31) };
        var last = sample.Points[2] with { From = new DateOnly(2024, 1, 1), To = new DateOnly(2024, 12, 31) };
        var history = sample with { Step = HistoryStepDto.Year, Points = [first, last] };

        var model = Model(history);

        Assert.Equal([2021, 2024], model.Points.Select(point => point.Slot));
    }

    [Fact]
    public void ThePointNames_SayPeriodValueUnitAndFigure()
    {
        var model = Model(HistorySample.Electricity());

        Assert.Equal("Januar 2025, 27,8 ct/kWh, Arbeitspreis", model.Points[0].Name);
        Assert.Equal("März 2025, 31,2 ct/kWh, Arbeitspreis, zu prüfen", model.Points[2].Name);
    }

    [Fact]
    public void AMonthWithoutTheFigure_IsARowButNoPoint()
    {
        var model = Model(HistorySample.Electricity(HistoryViewDto.Consumption));

        Assert.Equal([0, 2], model.Points.Select(point => point.Row));
        Assert.Null(model.Rows[1].Change);
        Assert.Null(model.Rows[1].Direction);
        Assert.Equal("Gestiegen (+4 %)", model.Rows[2].Change);
        Assert.True(model.HasChart);
    }

    [Fact]
    public void TheRunningMonth_ShowsItsLastDay_AndHasNoConsumptionPoint()
    {
        var history = HistorySample.Electricity(HistoryViewDto.Consumption);
        var last = history.Points[2] with { To = new DateOnly(2025, 3, 14), Partial = true, Change = null };
        var model = Model(history with { Points = [history.Points[0], history.Points[1], last] });

        Assert.Equal("März 2025 (bis 14.03.2025)", model.Rows[2].Period);
        Assert.Equal("2.500", model.Rows[2].Consumption);
        Assert.Null(model.Rows[2].Change);
        Assert.Equal([0], model.Points.Select(point => point.Row));

        // The price of the running month is a real price: it stays a point.
        Assert.Equal(3, Model(HistorySample.Electricity() with { Points = [history.Points[0], history.Points[1], last] }).Points.Count);
    }

    [Fact]
    public void WithOneValue_ThereIsNoChart()
    {
        var one = HistorySample.Electricity() with { Points = [HistorySample.Electricity().Points[0]] };

        Assert.False(Model(one).HasChart);
    }

    [Fact]
    public void InEnglish_TheSameRowsAreWrittenTheEnglishWay()
    {
        var history = HistorySample.Electricity();
        var (format, texts) = HistorySample.Tools(history, "en");
        var model = new HistoryModel(history, format, texts);

        Assert.Equal("January 2025, 27.8 ct/kWh, Working price", model.Points[0].Name);
        Assert.Equal("Up (+7.9%)", model.Rows[1].Change);
    }

    private static HistoryModel Model(UtilityHistoryDto history)
    {
        var (format, texts) = HistorySample.Tools(history);
        return new HistoryModel(history, format, texts);
    }
}
