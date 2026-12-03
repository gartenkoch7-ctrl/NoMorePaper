using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Readings;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply.Readings;

public sealed class ReadingPlausibilityTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid s_meter = Guid.CreateVersion7();

    [Fact]
    public void TheFirstValue_IsPlausible() =>
        Assert.True(ReadingPlausibility.Assess([], new DateOnly(2026, 12, 1), 500m, Unit.KilowattHour).IsPlausible);

    [Fact]
    public void ALowerValueThanAnEarlierDay_AsksBack()
    {
        var finding = ReadingPlausibility.Assess([At(1, 1000m)], new DateOnly(2026, 11, 5), 990m, Unit.KilowattHour);

        Assert.Equal(new PlausibilityFinding(PlausibilityKind.LowerThanEarlier, new DateOnly(2026, 11, 1), 1000m), finding);
    }

    [Fact]
    public void AHigherValueThanALaterDay_AsksBack()
    {
        var finding = ReadingPlausibility.Assess([At(10, 1000m)], new DateOnly(2026, 11, 5), 1100m, Unit.KilowattHour);

        Assert.Equal(PlausibilityKind.HigherThanLater, finding.Kind);
        Assert.Equal(new DateOnly(2026, 11, 10), finding.ReferenceDay);
    }

    [Fact]
    public void TheValueOfTheSameDay_IsNotItsOwnNeighbour()
    {
        // The stored value of that day is what a new one would replace.
        Assert.True(ReadingPlausibility.Assess([At(5, 2000m)], new DateOnly(2026, 11, 5), 100m, Unit.KilowattHour).IsPlausible);
    }

    [Fact]
    public void AJumpFarAboveTheUsualConsumption_AsksBack()
    {
        // About 10 kWh a day for a month, then 3000 kWh within 5 days.
        Reading[] history = [At(1, 1000m), At(11, 1100m), At(21, 1200m), At(30, 1290m)];

        var finding = ReadingPlausibility.Assess(history, new DateOnly(2026, 12, 4), 4290m, Unit.KilowattHour);

        Assert.Equal(PlausibilityKind.UnusuallyLarge, finding.Kind);
        Assert.True(ReadingPlausibility.Assess(history, new DateOnly(2026, 12, 4), 1340m, Unit.KilowattHour).IsPlausible);
    }

    [Fact]
    public void WithoutTwoEarlierValues_ThereIsNoUsualToJudgeBy() =>
        Assert.True(ReadingPlausibility.Assess([At(1, 1000m)], new DateOnly(2026, 12, 20), 9000m, Unit.KilowattHour).IsPlausible);

    private static Reading At(int dayOfNovember, decimal value) =>
        Reading.Record(s_meter, new DateOnly(2026, 11, 1).AddDays(dayOfNovember - 1), value, ReadingSource.Manual, null, s_at);
}
