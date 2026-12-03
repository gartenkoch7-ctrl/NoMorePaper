using System.Globalization;
using System.Resources;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Supply.History;

public sealed class HistoryTextsTests
{
    private static readonly HistorySummaryDto s_rose = new(
        new DateOnly(2025, 1, 1), 0.278m, new DateOnly(2025, 3, 1), 0.312m, new HistoryChangeDto(0.1223m, HistoryDirectionDto.Rose), null, 3);

    [Fact]
    public void TheSummary_SaysFromWhereToWhere_WithThePercentage()
    {
        var (_, texts) = HistorySample.Tools(HistorySample.Electricity());

        Assert.Equal(
            "Der Arbeitspreis stieg von 27,8 ct/kWh im Januar 2025 auf 31,2 ct/kWh im März 2025, das sind +12,2 %.",
            texts.Summary(s_rose));
    }

    [Fact]
    public void TheSummary_InEnglish()
    {
        var (_, texts) = HistorySample.Tools(HistorySample.Electricity(), "en");

        Assert.Equal(
            "The working price rose from 27.8 ct/kWh in January 2025 to 31.2 ct/kWh in March 2025, that is +12.2%.",
            texts.Summary(s_rose));
    }

    [Fact]
    public void AnUnchangedFigure_IsSaidAsSuch()
    {
        var (_, texts) = HistorySample.Tools(HistorySample.Electricity());
        var same = s_rose with { FirstValue = 0.312m, Change = new HistoryChangeDto(0m, HistoryDirectionDto.Same) };

        Assert.Equal("Der Arbeitspreis blieb von Januar 2025 bis März 2025 gleich bei 31,2 ct/kWh.", texts.Summary(same));
        Assert.Equal("Preis unverändert", texts.Badge(HistoryDirectionDto.Same));
    }

    [Fact]
    public void TheConsumptionSummary_AddsTheTotal()
    {
        var history = HistorySample.Electricity(HistoryViewDto.Consumption);
        var (_, texts) = HistorySample.Tools(history);
        var summary = new HistorySummaryDto(
            new DateOnly(2025, 1, 1), 300m, new DateOnly(2025, 3, 1), 250m, new HistoryChangeDto(-0.1667m, HistoryDirectionDto.Fell), 550m, 2);

        Assert.Equal(
            "Der Verbrauch sank von 300 kWh im Januar 2025 auf 250 kWh im März 2025, das sind -16,7 %. Zusammen 550 kWh in 2 Monaten.",
            texts.Summary(summary));
        Assert.Equal("Verbrauch gesunken", texts.Badge(HistoryDirectionDto.Fell));
    }

    [Fact]
    public void TheComparison_NamesTheTargetAndTheEarlierTariffs()
    {
        var comparison = new HistoryComparisonDto(
            0.30m, 0.336m, false, new HistoryChangeDto(0.12m, HistoryDirectionDto.Rose),
            new TariffPriceDto(new DateOnly(2026, 3, 1), 0.336m),
            new TariffPriceDto(new DateOnly(2025, 1, 1), 0.30m), new HistoryChangeDto(0.12m, HistoryDirectionDto.Rose),
            new TariffPriceDto(new DateOnly(2024, 1, 1), 0.25m), new HistoryChangeDto(0.344m, HistoryDirectionDto.Rose));
        var (_, texts) = HistorySample.Tools(HistorySample.Electricity(comparison: comparison));

        Assert.Equal(
            [
                "Der aktuelle Arbeitspreis von 33,6 ct/kWh liegt 12 % über deinem Wunschpreis von 30,0 ct/kWh.",
                "Gegenüber dem vorigen Tarif ab 01.01.2025 (30,0 ct/kWh) stieg der Arbeitspreis auf 33,6 ct/kWh, das sind +12 %.",
                "Gegenüber dem ersten bekannten Tarif ab 01.01.2024 (25,0 ct/kWh) stieg der Arbeitspreis auf 33,6 ct/kWh, das sind +34,4 %.",
            ],
            texts.Comparison());
    }

    [Fact]
    public void BelowTheTarget_AndWithOneTariff()
    {
        var comparison = new HistoryComparisonDto(
            0.40m, 0.38m, true, new HistoryChangeDto(-0.05m, HistoryDirectionDto.Fell),
            new TariffPriceDto(new DateOnly(2026, 3, 1), 0.336m), null, null, null, null);
        var (_, texts) = HistorySample.Tools(HistorySample.Electricity(HistoryViewDto.EffectivePrice, comparison));

        Assert.Equal(
            [
                "Der aktuelle effektive Preis von 38,0 ct/kWh liegt 5 % unter deinem Wunschpreis von 40,0 ct/kWh.",
                "Aktueller Tarif: Arbeitspreis 33,6 ct/kWh seit 01.03.2026; ein früherer Tarif ist nicht bekannt.",
            ],
            texts.Comparison());
    }

    [Fact]
    public void WithoutTargetAndTariff_ItSaysWhatIsMissing()
    {
        var (_, texts) = HistorySample.Tools(HistorySample.Electricity());

        var sentences = texts.Comparison();

        Assert.Equal(2, sentences.Count);
        Assert.StartsWith("Kein Wunschpreis eingetragen.", sentences[0], StringComparison.Ordinal);
        Assert.StartsWith("Noch kein Tarif bekannt", sentences[1], StringComparison.Ordinal);
    }

    [Fact]
    public void ATargetThatCannotBeConverted_IsNotCalledMissing()
    {
        var comparison = HistorySample.NoComparison with { TargetNotComparable = true };
        var (_, texts) = HistorySample.Tools(HistorySample.Electricity(comparison: comparison));

        Assert.StartsWith("Dein Wunschpreis gilt je Kubikmeter.", texts.Comparison()[0], StringComparison.Ordinal);
    }

    [Fact]
    public void TheChartName_SaysFigureUnitCountAndPeriod()
    {
        var (_, texts) = HistorySample.Tools(HistorySample.Electricity());

        Assert.Equal(
            "Diagramm Arbeitspreis in ct/kWh: 3 Punkte von Januar 2025 bis März 2025",
            texts.ChartName(3, new DateOnly(2025, 1, 1), new DateOnly(2025, 3, 1)));
    }

    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    public void EveryComposedKey_HasATextInBothLanguages(string culture)
    {
        var strings = new ResourceManager("NoMorePaper.Web.Client.Localization.Strings", typeof(Strings).Assembly);
        var info = culture == "de" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(culture);
        var directions = Enum.GetNames<HistoryDirectionDto>();
        var keys = Enum.GetNames<HistoryViewDto>().SelectMany(view => new[] { "HistView" + view, "HistSubject" + view })
            .Concat(Enum.GetNames<HistoryRangeDto>().Select(range => "HistRange" + range))
            .Concat(directions.SelectMany(direction => new[]
            {
                "Hist" + direction, "Hist" + direction + "Word", "HistBadgePrice" + direction, "HistBadgeConsumption" + direction,
                "HistSummary" + direction, "HistAgainst" + direction,
            }));

        // Without parents: GetString would fall back to German and hide a missing English text.
        var set = strings.GetResourceSet(info, createIfNotExists: true, tryParents: false);
        Assert.NotNull(set);
        Assert.All(keys, key => Assert.False(string.IsNullOrWhiteSpace(set.GetString(key)), $"{culture}: {key}"));
    }
}
