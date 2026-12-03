using System.Globalization;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Supply.Alerts;
using NoMorePaper.Web.Client.Tests.Supply.History;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Supply.Alerts;

/// <summary>The word, the symbol and the sentence of every kind of note, in both languages.</summary>
public sealed class AlertTextsTests
{
    private static readonly DateOnly s_day = new(2027, 4, 1);

    private static AlertTexts Texts(string culture) => new(new ResxLocalizer(culture), CultureInfo.GetCultureInfo(culture));

    public static TheoryData<ContractAlertKindDto> Kinds() => new(Enum.GetValues<ContractAlertKindDto>());

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryKind_HasASymbol_AndAWordInBothLanguages(ContractAlertKindDto kind)
    {
        Assert.False(string.IsNullOrWhiteSpace(AlertTexts.Symbol(kind)));
        Assert.False(string.IsNullOrWhiteSpace(Texts("de").Name(kind)));
        Assert.False(string.IsNullOrWhiteSpace(Texts("en").Name(kind)));
    }

    [Fact]
    public void ThePriceIncrease_NamesDayPricesAndChange()
    {
        var alert = new ContractAlertDto(ContractAlertKindDto.PriceIncrease, s_day, 0.33m, 0.30m, 0.1m, "EUR");

        Assert.Equal("Preiserhöhung ab 01.04.2027: Arbeitspreis von 0,30 EUR auf 0,33 EUR je Einheit, das sind 10 % mehr.", Texts("de-DE").Sentence(alert));
        Assert.Equal("Price increase from 4/1/2027: working price from 0.30 EUR to 0.33 EUR per unit, 10 % more.", Texts("en-US").Sentence(alert));
    }

    [Fact]
    public void ThePriceIncrease_WithoutPrices_SaysOnlyTheDay()
    {
        var alert = new ContractAlertDto(ContractAlertKindDto.PriceIncrease, s_day, null, null, null, "EUR");

        Assert.Equal("Preiserhöhung ab 01.04.2027 angekündigt.", Texts("de-DE").Sentence(alert));
    }

    [Fact]
    public void HighUsage_NamesDayAmountRatioAndMedian()
    {
        var alert = new ContractAlertDto(ContractAlertKindDto.HighUsage, new DateOnly(2026, 2, 10), 50m, 10m, 5m, null);

        Assert.Equal("Am 10.02.2026 lag der Verbrauch bei 50, das 5-Fache des Medians der 30 Tage davor (10).", Texts("de-DE").Sentence(alert));
        Assert.Equal("On 2/10/2026 the usage was 50, 5 times the median of the 30 days before (10).", Texts("en-US").Sentence(alert));
    }

    [Theory]
    [InlineData(ContractAlertKindDto.PrepaymentTooHigh, 0.4815, "darüber", "above")]
    [InlineData(ContractAlertKindDto.PrepaymentTooLow, -0.5062, "darunter", "below")]
    public void ThePrepayment_NamesBothSums_AndTheDirectionInWords(ContractAlertKindDto kind, double deviation, string de, string en)
    {
        var alert = new ContractAlertDto(kind, null, 1800m, 1215m, (decimal)deviation, "EUR");

        Assert.EndsWith($"{de}.", Texts("de-DE").Sentence(alert), StringComparison.Ordinal);
        Assert.EndsWith($"{en}.", Texts("en-US").Sentence(alert), StringComparison.Ordinal);
        Assert.Contains("1.800,00 EUR", Texts("de-DE").Sentence(alert), StringComparison.Ordinal);
        Assert.Contains("1,215.00 EUR", Texts("en-US").Sentence(alert), StringComparison.Ordinal);
    }

    [Fact]
    public void ReadingDue_NamesTheDay()
    {
        var alert = new ContractAlertDto(ContractAlertKindDto.ReadingDue, new DateOnly(2026, 12, 31), null, null, null, null);

        Assert.Equal("Der Zähler sollte bis zum 31.12.2026 abgelesen werden.", Texts("de-DE").Sentence(alert));
    }

    [Fact]
    public void ANoteWithoutItsFigures_FallsBackToTheWord_NeverThrows()
    {
        foreach (var kind in Enum.GetValues<ContractAlertKindDto>())
        {
            var sentence = Texts("de-DE").Sentence(new ContractAlertDto(kind, null, null, null, null, null));
            Assert.False(string.IsNullOrWhiteSpace(sentence));
        }
    }
}
