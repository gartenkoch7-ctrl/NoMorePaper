using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Supply.History;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.History;

public sealed class GetContractHistoryTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task BuildsTheMonths_WithTheirChange_TheSummaryAndTheComparison()
    {
        var data = new HistoryData()
            .Tariff(new DateOnly(2025, 1, 1), new DateOnly(2026, 2, 28), 0.30m)
            .Tariff(new DateOnly(2026, 3, 1), null, 0.336m)
            .MonthEnds(new DateOnly(2025, 12, 31), 12, 1000m, 300m);
        data.Contract.SetCosts(null, 0.30m, HistoryData.At);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.TwelveMonths, HistoryView.WorkingPrice, Ct);

        Assert.NotNull(history);
        Assert.Equal(HistoryStep.Month, history.Step);
        Assert.Equal(12, history.Points.Count);
        Assert.Equal(new DateOnly(2026, 1, 1), history.Points[0].Figures.Period.From);
        Assert.Equal(new DateOnly(2026, 12, 14), history.Points[^1].Figures.Period.To);
        Assert.Equal(new HistoryChange(0.12m, HistoryDirection.Rose), history.Points[2].Change);
        Assert.Equal(HistoryDirection.Same, history.Points[3].Change!.Direction);

        Assert.Equal(new HistoryChange(0.12m, HistoryDirection.Rose), history.Summary!.Change);
        Assert.Equal(0.336m, history.Comparison.Current!.WorkingPrice);
        Assert.Equal(new HistoryChange(0.12m, HistoryDirection.Rose), history.Comparison.AgainstTarget);
        Assert.Equal("Stadtwerke Beispiel", history.Provider);
        Assert.Equal(Unit.KilowattHour, history.PriceUnit);
        Assert.Equal("EUR", history.Currency);
    }

    [Fact]
    public async Task TheConsumptionView_ChangesByConsumption()
    {
        var data = new HistoryData()
            .Reading(new DateOnly(2026, 9, 30), 1000m).Reading(new DateOnly(2026, 10, 31), 1310m).Reading(new DateOnly(2026, 11, 30), 1610m);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.ThreeYears, HistoryView.Consumption, Ct);

        // September has only its last day's value and December no value yet: only October and November have a consumption.
        Assert.Equal([310m, 300m], history!.Points.Select(point => point.Figures.Consumption));
        Assert.Equal(HistoryDirection.Fell, history.Points[1].Change!.Direction);
        Assert.Equal(610m, history.Summary!.Total);
        Assert.Null(history.Comparison.Current);
    }

    [Fact]
    public async Task TheRunningMonth_IsListedButNotComparedByConsumption()
    {
        // Values every month end and today: December has 14 days of consumption, far less than a full month.
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m)
            .MonthEnds(new DateOnly(2026, 9, 30), 3, 1000m, 300m).Reading(new DateOnly(2026, 12, 14), 1740m);
        data.Contract.SetCosts(null, 0.30m, HistoryData.At);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.TwelveMonths, HistoryView.Consumption, Ct);

        var december = history!.Points[^1];
        Assert.True(december.Figures.Partial);
        Assert.Equal(140m, december.Figures.Consumption);
        Assert.Null(december.Change);
        Assert.False(history.Points[^2].Figures.Partial);
        Assert.Equal((new DateOnly(2026, 11, 1), 300m, 2), (history.Summary!.LastFrom, history.Summary.LastValue, history.Summary.Count));

        var effective = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.TwelveMonths, HistoryView.EffectivePrice, Ct);
        Assert.Equal(effective!.Points[^2].Figures.EffectivePrice, effective.Comparison.ComparedPrice);
    }

    [Fact]
    public async Task ATargetPerCubicMetreWithoutFactor_IsSetButNotComparable()
    {
        var data = new HistoryData(Commodity.Gas, Unit.CubicMetre).Tariff(new DateOnly(2026, 1, 1), null, 0.10m);
        data.Contract.SetCosts(null, 1.20m, HistoryData.At);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.TwelveMonths, HistoryView.WorkingPrice, Ct);

        Assert.Null(history!.Comparison.TargetPrice);
        Assert.True(history.Comparison.TargetNotComparable);
    }

    [Fact]
    public async Task AContractThatEndsToday_ItsLastMonthIsPartial()
    {
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m);
        data.Contract.End(new DateOnly(2026, 12, 14), HistoryData.At);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.TwelveMonths, HistoryView.WorkingPrice, Ct);

        Assert.True(history!.Points[^1].Figures.Partial);
        Assert.False(history.Points[^2].Figures.Partial);
    }

    [Fact]
    public async Task AnEndedContract_EndsOnItsLastDay_AFullLastMonthIsNotPartial()
    {
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m);
        data.Contract.End(new DateOnly(2026, 4, 30), HistoryData.At);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.ThreeYears, HistoryView.WorkingPrice, Ct);

        Assert.Equal(new DateOnly(2026, 4, 30), history!.Points[^1].Figures.Period.To);
        Assert.Equal(4, history.Points.Count);
        Assert.All(history.Points, point => Assert.False(point.Figures.Partial));
    }

    [Fact]
    public async Task AContractEndedMidMonth_HasAPartialLastMonth_WhichIsNotComparedByConsumption()
    {
        // Values every month end and on the last day: April has 14 days of consumption, far less than a full month.
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m)
            .MonthEnds(new DateOnly(2026, 1, 31), 3, 1000m, 300m).Reading(new DateOnly(2026, 4, 14), 1740m);
        data.Contract.End(new DateOnly(2026, 4, 14), HistoryData.At);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.ThreeYears, HistoryView.Consumption, Ct);

        var april = history!.Points[^1];
        Assert.True(april.Figures.Partial);
        Assert.Equal(new DateOnly(2026, 4, 14), april.Figures.Period.To);
        Assert.Equal(140m, april.Figures.Consumption);
        Assert.Null(april.Change);
        Assert.Equal((new DateOnly(2026, 3, 1), 300m, 2), (history.Summary!.LastFrom, history.Summary.LastValue, history.Summary.Count));
    }

    [Fact]
    public async Task AllOverManyYears_ShowsYears_AndTheLastYearOfAnEndedContractIsPartial()
    {
        var data = new HistoryData().Tariff(new DateOnly(2021, 1, 1), null, 0.30m);
        data.Contract.End(new DateOnly(2026, 6, 14), HistoryData.At);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.All, HistoryView.WorkingPrice, Ct);

        Assert.Equal(HistoryStep.Year, history!.Step);
        Assert.Equal(6, history.Points.Count);
        Assert.Equal(new DateOnly(2026, 6, 14), history.Points[^1].Figures.Period.To);
        Assert.True(history.Points[^1].Figures.Partial);
        Assert.All(history.Points.Take(5), point => Assert.False(point.Figures.Partial));
    }

    [Fact]
    public async Task AllOverManyYears_TheRunningYearIsPartial()
    {
        var data = new HistoryData().Tariff(new DateOnly(2021, 1, 1), null, 0.30m);

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.All, HistoryView.WorkingPrice, Ct);

        Assert.Equal(HistoryStep.Year, history!.Step);
        Assert.True(history.Points[^1].Figures.Partial);
    }

    [Fact]
    public async Task WithoutValues_ThereAreNoPointsAndNoSummary()
    {
        var data = new HistoryData();

        var history = await Get(data, data.Owner).GetAsync(data.Contract.Id, HistoryRange.All, HistoryView.WorkingPrice, Ct);

        Assert.NotNull(history);
        Assert.Empty(history.Points);
        Assert.Null(history.Summary);
    }

    [Fact]
    public async Task APrivateContractOfSomebodyElse_IsUnknown()
    {
        var data = new HistoryData();
        data.Contract.SetPrivate(true, HistoryData.At);

        Assert.Null(await Get(data, Guid.CreateVersion7()).GetAsync(data.Contract.Id, HistoryRange.All, HistoryView.WorkingPrice, Ct));
        Assert.Null(await Get(data, data.Owner).GetAsync(Guid.CreateVersion7(), HistoryRange.All, HistoryView.WorkingPrice, Ct));
    }

    private static GetContractHistory Get(HistoryData data, Guid account) =>
        new(new FakeHistoryStore(data), new FakeCurrentAccount { Id = account }, new FixedClock(s_now), NullLogger<GetContractHistory>.Instance);
}
