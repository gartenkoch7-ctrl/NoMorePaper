using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Analysis;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply.Analysis;

public sealed class ReadingConflictTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 31, 20, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_day = new(2026, 12, 31);

    [Theory]
    [InlineData(ReadingSource.HomeAssistant, ReadingSource.Invoice, true)]
    [InlineData(ReadingSource.HomeAssistant, ReadingSource.HomeAssistant, true)]
    [InlineData(ReadingSource.Invoice, ReadingSource.Photo, false)]
    [InlineData(ReadingSource.Manual, ReadingSource.Invoice, false)]
    [InlineData(ReadingSource.Photo, ReadingSource.Manual, true)]
    public void Decide_ReplacesWithASameOrStrongerSource(ReadingSource existing, ReadingSource incoming, bool replace) =>
        Assert.Equal(new ReadingDecision(replace, Conflict: false), ReadingConflict.Decide(Stored(existing, 1000m), incoming, 1000.5m, 1m));

    [Fact]
    public void Decide_MarksAConflict_WhenOtherSourcesDifferMuch()
    {
        var invoice = Stored(ReadingSource.Invoice, 40123m);

        // A misread digit on an old meter: 90 kWh apart, a share of the meter value would hide it.
        Assert.Equal(new ReadingDecision(Replace: false, Conflict: true), ReadingConflict.Decide(invoice, ReadingSource.HomeAssistant, 40213m, 1m));
        Assert.Equal(new ReadingDecision(Replace: true, Conflict: true), ReadingConflict.Decide(invoice, ReadingSource.Manual, 40113m, 1m));
        Assert.Equal(new ReadingDecision(Replace: false, Conflict: false), ReadingConflict.Decide(invoice, ReadingSource.Photo, 40133m, 10m));
    }

    [Fact]
    public void Decide_SameSourceAgain_IsNeverAConflict() =>
        Assert.Equal(
            new ReadingDecision(Replace: true, Conflict: false),
            ReadingConflict.Decide(Stored(ReadingSource.HomeAssistant, 1000m), ReadingSource.HomeAssistant, 2000m, 1m));

    [Theory]
    [InlineData("1000", "1001", false)]
    [InlineData("1000", "1001.001", true)]
    [InlineData("0", "0", false)]
    [InlineData("-5", "5", true)]
    public void Differs_ComparesTheDifferenceWithTheTolerance(string first, string second, bool differs) =>
        Assert.Equal(differs, ReadingConflict.Differs(Parse(first), Parse(second), 1m));

    [Fact]
    public void ATolerance_IsNeverNegative_AndTheUnitKnown()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadingConflict.Differs(1m, 2m, -0.001m));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadingConflict.Decide(Stored(ReadingSource.Manual, 1m), ReadingSource.Manual, 1m, -1m));
        Assert.Throws<ArgumentNullException>(() => ReadingConflict.Decide(null!, ReadingSource.Manual, 1m, 1m));
        Assert.Throws<ArgumentNullException>(() => ReadingConflict.ToleranceFor(null!, s_day, Unit.KilowattHour));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadingConflict.MinimumTolerance((Unit)99));
    }

    [Fact]
    public void ToleranceFor_IsTheMedianDayOfTheLast30Days_AtLeastTheMinimum()
    {
        var usage = new List<DailyUsage>
        {
            new(s_day.AddDays(-31), 500m),
            new(s_day.AddDays(-3), 8m),
            new(s_day.AddDays(-2), 12m),
            new(s_day.AddDays(-1), 30m),
            new(s_day, 900m),
        };

        Assert.Equal(12m, ReadingConflict.ToleranceFor(usage, s_day, Unit.KilowattHour));
        Assert.Equal(1m, ReadingConflict.ToleranceFor([], s_day, Unit.CubicMetre));
        Assert.Equal(1m, ReadingConflict.ToleranceFor([new DailyUsage(s_day.AddDays(-1), 0.2m)], s_day, Unit.KilowattHour));
    }

    [Fact]
    public void ToleranceFor_AMeterCountingMegawattHours_StartsAtOneKilowattHour()
    {
        Assert.Equal(0.001m, ReadingConflict.ToleranceFor([], s_day, Unit.MegawattHour));
        Assert.Equal(0.05m, ReadingConflict.ToleranceFor([new DailyUsage(s_day.AddDays(-1), 0.05m)], s_day, Unit.MegawattHour));
    }

    private static Reading Stored(ReadingSource source, decimal value) =>
        Reading.Record(Guid.CreateVersion7(), s_day, value, source, source == ReadingSource.Invoice ? Guid.CreateVersion7() : null, s_at);

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
