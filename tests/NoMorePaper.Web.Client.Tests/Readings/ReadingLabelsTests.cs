using System.Globalization;
using System.Resources;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Localization;
using NoMorePaper.Web.Client.Readings;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Readings;

/// <summary>Every status and source is a symbol plus a word, in both languages; nothing is shown by colour alone.</summary>
public sealed class ReadingLabelsTests
{
    [Fact]
    public void EveryStatusAndSource_HasItsOwnWordAndSymbol()
    {
        var statuses = Enum.GetValues<ReadingStatusDto>();
        var sources = Enum.GetValues<ReadingSourceDto>();

        Assert.Equal(statuses.Length, statuses.Select(ReadingLabels.StatusKey).Distinct().Count());
        Assert.Equal(statuses.Length, statuses.Select(ReadingLabels.StatusIcon).Distinct().Count());
        Assert.Equal(sources.Length, sources.Select(ReadingLabels.SourceKey).Distinct().Count());
        Assert.Equal(sources.Length, sources.Select(ReadingLabels.SourceIcon).Distinct().Count());
    }

    [Fact]
    public void EverySensorStatus_HasItsOwnWord()
    {
        var statuses = Enum.GetValues<HaSensorStatusDto>();

        Assert.Equal(statuses.Length, statuses.Select(ReadingLabels.SensorStatusKey).Distinct().Count());
    }

    [Theory]
    [InlineData(UnitDto.KilowattHour, "kWh")]
    [InlineData(UnitDto.CubicMetre, "m³")]
    [InlineData(UnitDto.MegawattHour, "MWh")]
    public void UnitsAreWrittenAsOnTheMeter(UnitDto unit, string expected) =>
        Assert.Equal(expected, ReadingLabels.Unit(unit));

    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    public void EveryKey_HasATextInBothLanguages(string culture)
    {
        var strings = new ResourceManager("NoMorePaper.Web.Client.Localization.Strings", typeof(Strings).Assembly);
        // German is the neutral resource (Strings.resx, no satellite), English has its own file.
        var info = culture == "de" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(culture);
        var keys = Enum.GetValues<ReadingStatusDto>().Select(ReadingLabels.StatusKey)
            .Concat(Enum.GetValues<ReadingSourceDto>().Select(ReadingLabels.SourceKey))
            .Concat(Enum.GetValues<CommodityDto>().Select(ReadingLabels.CommodityKey))
            .Concat(Enum.GetValues<ReadingWarningDto>().Select(ReadingLabels.WarningKey))
            .Concat(Enum.GetValues<HaSensorStatusDto>().Select(ReadingLabels.SensorStatusKey));

        // Without parents: GetString would fall back to German and hide a missing English text.
        var set = strings.GetResourceSet(info, createIfNotExists: true, tryParents: false);
        Assert.NotNull(set);
        Assert.All(keys, key => Assert.False(string.IsNullOrWhiteSpace(set.GetString(key)), $"{culture}: {key}"));
    }
}
