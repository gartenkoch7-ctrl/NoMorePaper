using NoMorePaper.Application.Supply.History;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.History;

public sealed class HistoryChangeTests
{
    [Theory]
    [InlineData(0.30, 0.336, 0.12, HistoryDirection.Rose)]
    [InlineData(0.40, 0.30, -0.25, HistoryDirection.Fell)]
    [InlineData(0.30, 0.30, 0, HistoryDirection.Same)]
    public void GivesTheFractionAndTheWord(decimal from, decimal to, decimal fraction, HistoryDirection direction) =>
        Assert.Equal(new HistoryChange(fraction, direction), HistoryChange.Between(from, to));

    [Fact]
    public void AChangeThatRoundsToZeroPercent_IsTheSame()
    {
        // +0.04 % shows as "0 %": the word must not say "Gestiegen" next to it.
        var change = HistoryChange.Between(100m, 100.04m);

        Assert.Equal(0.0004m, change.Fraction);
        Assert.Equal(HistoryDirection.Same, change.Direction);
    }

    [Fact]
    public void AChangeThatRoundsToOneTenthOfAPercent_HasItsDirection()
    {
        Assert.Equal(HistoryDirection.Rose, HistoryChange.Between(100m, 100.05m).Direction);
        Assert.Equal(HistoryDirection.Fell, HistoryChange.Between(100m, 99.95m).Direction);
    }

    [Fact]
    public void FromZero_HasNoPercentButADirection()
    {
        Assert.Equal(new HistoryChange(null, HistoryDirection.Rose), HistoryChange.Between(0m, 5m));
        Assert.Equal(new HistoryChange(null, HistoryDirection.Same), HistoryChange.Between(0m, 0m));
    }
}
