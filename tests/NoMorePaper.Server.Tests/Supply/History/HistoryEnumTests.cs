using System.Globalization;
using NoMorePaper.Application.Supply.History;
using NoMorePaper.Contracts.Supply;
using Xunit;

namespace NoMorePaper.Server.Tests.Supply.History;

/// <summary>HistoryMapping casts the Application enums to the DTO enums by number: names and order must stay the same.</summary>
public sealed class HistoryEnumTests
{
    [Fact]
    public void TheDtoEnums_HaveTheNamesAndNumbersOfTheApplicationOnes()
    {
        AssertSame<HistoryRange, HistoryRangeDto>();
        AssertSame<HistoryView, HistoryViewDto>();
        AssertSame<HistoryStep, HistoryStepDto>();
        AssertSame<HistoryDirection, HistoryDirectionDto>();
    }

    private static void AssertSame<TFrom, TTo>()
        where TFrom : struct, Enum
        where TTo : struct, Enum
    {
        Assert.Equal(Enum.GetNames<TFrom>(), Enum.GetNames<TTo>());
        Assert.Equal(Enum.GetValues<TFrom>().Select(value => Convert.ToInt32(value, CultureInfo.InvariantCulture)), Enum.GetValues<TTo>().Select(value => Convert.ToInt32(value, CultureInfo.InvariantCulture)));
    }
}
