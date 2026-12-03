using NoMorePaper.Application.Contracts.Recognition;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts.Recognition;

public sealed class ContractHintsTests
{
    [Theory]
    [InlineData(ContractSamples.Bill)]
    [InlineData(ContractSamples.PriceLetter)]
    [InlineData("Ihr Wasserverbrauch: 84 m³ laut Zählerstand")]
    [InlineData("Fernwärme – Grundpreis ab 01.01.2027")]
    [InlineData("Erdgas Tarif, Arbeitspreis 9,8 ct/kWh")]
    [InlineData("Electricity bill, unit rate 0.31 per kWh")]
    public void HasHints_NeedsACommodityAndAUtilityTerm(string text) => Assert.True(ContractHints.HasHints(text));

    [Theory]
    [InlineData("Abschlagsrechnung Strom November 2026: Der Abschlag von 84,20 EUR wird abgebucht.")]
    [InlineData("Arbeitspreis 31,20 ct/kWh")]
    [InlineData("Stromkasten im Keller, Wasserrohr")]
    [InlineData("Rechnung Handwerker, 3 m Kabel")]
    [InlineData("")]
    public void HasHints_IsFalse_WithoutBoth(string text) => Assert.False(ContractHints.HasHints(text));

    [Fact]
    public void Excerpts_KeepTheHead_AndTheTextAroundTheTerms()
    {
        var filler = string.Join(' ', Enumerable.Repeat("Lorem ipsum dolor sit amet.", 120));
        var text = $"{ContractSamples.Provider}, Vertragsnummer VN 4711 0815\n{filler}\nArbeitspreis: 31,20 ct/kWh\n{filler}\nEnde";

        var excerpts = ContractHints.Excerpts(text);

        Assert.StartsWith(ContractSamples.Provider, excerpts, StringComparison.Ordinal);
        Assert.Contains("Arbeitspreis: 31,20 ct/kWh", excerpts, StringComparison.Ordinal);
        Assert.Contains(ContractHints.Separator.Trim(), excerpts, StringComparison.Ordinal);
        Assert.DoesNotContain("Ende", excerpts, StringComparison.Ordinal);
        Assert.True(excerpts.Length <= ContractHints.MaxExcerptLength);
    }

    [Fact]
    public void Excerpts_StayWithinTheLimit_ForAHugeText()
    {
        var text = string.Join('\n', Enumerable.Repeat("Zählerstand 12.345 kWh am 01.11.2025, Arbeitspreis 31,20 ct/kWh", 400));

        Assert.True(ContractHints.Excerpts(text, 1000).Length <= 1000);
    }

    [Fact]
    public void Excerpts_OfAShortText_AreTheWholeText() =>
        Assert.Equal(ContractSamples.Bill.ReplaceLineEndings("\n").Trim(), ContractHints.Excerpts(ContractSamples.Bill).Trim());
}
