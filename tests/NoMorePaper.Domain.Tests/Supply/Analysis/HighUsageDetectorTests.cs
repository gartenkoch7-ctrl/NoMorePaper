using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Analysis;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply.Analysis;

public sealed class HighUsageDetectorTests
{
    private static readonly DateOnly s_start = new(2028, 2, 1);
    private static readonly DateTimeOffset s_at = new(2028, 3, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Check_FlagsADay_AboveThreeTimesTheMedianOfTheThirtyDaysBefore()
    {
        var usage = Days(30, 10m).Append(new DailyUsage(s_start.AddDays(30), 30.01m)).ToList();

        var high = HighUsageDetector.Check(usage, s_start.AddDays(30));

        Assert.Equal(new HighUsageDay(s_start.AddDays(30), 30.01m, 10m, 3m), high);
        Assert.Null(HighUsageDetector.Check(Days(30, 10m).Append(new DailyUsage(s_start.AddDays(30), 30m)), s_start.AddDays(30)));
        Assert.Null(HighUsageDetector.Check(usage, s_start.AddDays(31)));
    }

    [Fact]
    public void Check_UsesOnlyTheWindow_AndTheFactorOfTheSetting()
    {
        // 40 days: the first ten very high ones lie outside the window of day 40.
        var usage = Days(10, 100m).Concat(Days(30, 10m, from: 10)).Append(new DailyUsage(s_start.AddDays(40), 25m)).ToList();

        Assert.Null(HighUsageDetector.Check(usage, s_start.AddDays(40)));
        Assert.Equal(2.5m, HighUsageDetector.Check(usage, s_start.AddDays(40), factor: 2m)?.Ratio);
    }

    [Fact]
    public void Check_WithoutBaseline_FlagsNothing()
    {
        var shortHistory = Days(HighUsageDetector.MinimumDays - 1, 1m).Append(new DailyUsage(s_start.AddDays(10), 100m));
        var zeroMedian = Days(20, 0m).Append(new DailyUsage(s_start.AddDays(20), 100m));

        Assert.Null(HighUsageDetector.Check(shortHistory, s_start.AddDays(10)));
        Assert.Null(HighUsageDetector.Check(zeroMedian, s_start.AddDays(20)));
        Assert.Empty(HighUsageDetector.Detect([]));
        Assert.NotNull(HighUsageDetector.Check(Days(HighUsageDetector.MinimumDays, 1m).Append(new DailyUsage(s_start.AddDays(10), 100m)), s_start.AddDays(10)));
    }

    [Fact]
    public void Detect_ListsEveryHighDay_InOrder()
    {
        var usage = Days(20, 2m).Concat([new DailyUsage(s_start.AddDays(25), 9m), new DailyUsage(s_start.AddDays(21), 7m)]).Reverse();

        var high = HighUsageDetector.Detect(usage);

        Assert.Equal([s_start.AddDays(21), s_start.AddDays(25)], high.Select(day => day.Day));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("100.1")]
    public void TheFactor_MustBeAboveOne(string factor)
    {
        var value = decimal.Parse(factor, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Throws<ArgumentOutOfRangeException>(() => HighUsageDetector.Check([], s_start, value));
        Assert.Throws<ArgumentOutOfRangeException>(() => HighUsageDetector.Detect([], value));
    }

    [Fact]
    public void Median_OfAnEvenCount_IsTheMeanOfTheMiddle()
    {
        Assert.Equal(2.5m, HighUsageDetector.Median([4m, 1m, 3m, 2m]));
        Assert.Equal(3m, HighUsageDetector.Median([5m, 1m, 3m]));
        Assert.Throws<ArgumentException>(() => HighUsageDetector.Median([]));
    }

    [Fact]
    public void DailyUsage_SpreadsAGapEvenly_AcrossTheLeapDay_AndSkipsAFallingMeter()
    {
        var meter = Guid.CreateVersion7();
        Reading At(int day, decimal value) => Reading.Record(meter, new DateOnly(2028, 2, 27).AddDays(day), value, ReadingSource.HomeAssistant, null, s_at);

        // 27.02. 100, 28.02. 110, 01.03. 116 (two days, leap day included), 02.03. 50 (new meter), 03.03. 51.
        var usage = DailyUsageSeries.From([At(3, 116m), At(0, 100m), At(1, 110m), At(4, 50m), At(5, 51m)]);

        Assert.Equal(
            [
                new DailyUsage(new DateOnly(2028, 2, 28), 10m),
                new DailyUsage(new DateOnly(2028, 2, 29), 3m),
                new DailyUsage(new DateOnly(2028, 3, 1), 3m),
                new DailyUsage(new DateOnly(2028, 3, 3), 1m),
            ],
            usage);
        Assert.Equal(0.333333m, DailyUsageSeries.From([At(0, 0m), At(3, 1m)])[0].Amount);
        Assert.Empty(DailyUsageSeries.From([At(0, 1m)]));
    }

    private static IEnumerable<DailyUsage> Days(int count, decimal amount, int from = 0) =>
        Enumerable.Range(from, count).Select(day => new DailyUsage(s_start.AddDays(day), amount));
}
