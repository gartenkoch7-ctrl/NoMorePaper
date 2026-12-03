using NoMorePaper.Web.Client.Supply.History;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Supply.History;

public sealed class ChartKeysTests
{
    [Theory]
    [InlineData(2, "ArrowRight", 3)]
    [InlineData(2, "ArrowDown", 3)]
    [InlineData(2, "ArrowLeft", 1)]
    [InlineData(2, "ArrowUp", 1)]
    [InlineData(2, "Home", 0)]
    [InlineData(2, "End", 4)]
    [InlineData(2, "Enter", 2)]
    [InlineData(2, "a", 2)]
    public void AKey_MovesToItsPoint(int current, string key, int expected) =>
        Assert.Equal(expected, ChartKeys.Next(current, 5, key));

    [Fact]
    public void TheEnds_DoNotWrapAround()
    {
        Assert.Equal(0, ChartKeys.Next(0, 5, "ArrowLeft"));
        Assert.Equal(4, ChartKeys.Next(4, 5, "ArrowRight"));
    }

    [Fact]
    public void WithoutPoints_NothingMoves() => Assert.Equal(0, ChartKeys.Next(0, 0, "End"));

    [Fact]
    public void EveryKeyThatMoves_IsHandled_SoTheBrowserDoesNotAlsoScroll()
    {
        foreach (var key in ChartKeys.Handled)
        {
            Assert.NotEqual(2, ChartKeys.Next(2, 5, key));
        }

        Assert.Equal(6, ChartKeys.Handled.Count);

        Assert.DoesNotContain("Tab", ChartKeys.Handled);
    }
}
