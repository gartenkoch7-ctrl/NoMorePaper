using NoMorePaper.Application.Cancellation;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Cancellation;

/// <summary>The three templates made into letters: complete, German, one line per value, blocked by a missing sender value.</summary>
public sealed class CancellationLetterTests
{
    private static readonly DateOnly s_today = new(2026, 12, 14);

    private static SenderProfile Sender(string name = "Anna Beispiel", string number = "Kd-4471") =>
        new(new PostalAddress(name, "Musterweg 12", "12345", "Beispielstadt"), number);

    private static LetterInput Input(SenderProfile? sender = null, string? contractNumber = "1234-567", DateOnly? cancelOn = null, DateOnly? priceFrom = null) =>
        new(sender ?? Sender(), "Stadtwerke Beispielstadt", contractNumber, Commodity.Electricity, cancelOn, priceFrom, s_today);

    public static TheoryData<CancellationKind> Kinds => new() { CancellationKind.Ordinary, CancellationKind.PriceIncrease, CancellationKind.Relocation };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryKind_IsComplete_WithNoPlaceholderLeft(CancellationKind kind)
    {
        var letter = CancellationLetter.Compose(kind, Input(cancelOn: new DateOnly(2027, 9, 30), priceFrom: new DateOnly(2027, 1, 1)));

        Assert.True(letter.IsComplete);
        Assert.DoesNotContain("{{", letter.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("}}", letter.Text, StringComparison.Ordinal);
        Assert.StartsWith("Anna Beispiel\nMusterweg 12\n12345 Beispielstadt\nKundennummer: Kd-4471\n", letter.Text, StringComparison.Ordinal);
        Assert.Contains("Stadtwerke Beispielstadt", letter.Text, StringComparison.Ordinal);
        Assert.Contains("Beispielstadt, 14.12.2026", letter.Text, StringComparison.Ordinal);
        Assert.Contains("Stromvertrag, Vertragsnummer 1234-567", letter.Text, StringComparison.Ordinal);
        Assert.EndsWith("Mit freundlichen Grüßen\n\nAnna Beispiel\n", letter.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOrdinaryLetter_NamesTheDateOfTheContractsEnd()
    {
        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input(cancelOn: new DateOnly(2027, 9, 30)));

        Assert.Contains("ordentlich zum 30.09.2027.", letter.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOrdinaryLetter_WithoutAKnownDate_CancelsAtTheEarliestPossibleDate()
    {
        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input());

        Assert.True(letter.IsComplete);
        Assert.Contains("ordentlich zum nächstmöglichen Zeitpunkt.", letter.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSpecialLetter_NamesThePriceIncrease_WithItsDateWhenKnown()
    {
        var known = CancellationLetter.Compose(CancellationKind.PriceIncrease, Input(priceFrom: new DateOnly(2027, 1, 1)));
        var unknown = CancellationLetter.Compose(CancellationKind.PriceIncrease, Input());

        Assert.Contains("Preiserhöhung mit Wirkung zum 01.01.2027 angekündigt", known.Text, StringComparison.Ordinal);
        Assert.Contains("Preiserhöhung angekündigt", unknown.Text, StringComparison.Ordinal);
        Assert.Contains("außerordentlich zum nächstmöglichen Zeitpunkt", unknown.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRelocationLetter_SaysSo()
    {
        var letter = CancellationLetter.Compose(CancellationKind.Relocation, Input());

        Assert.Contains("wegen Umzugs", letter.Text, StringComparison.Ordinal);
        Assert.Contains("wegen meines Umzugs", letter.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutACustomerOrContractNumber_TheirLinesAndClausesAreLeftOut()
    {
        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input(Sender(number: " "), contractNumber: null));

        Assert.True(letter.IsComplete);
        Assert.DoesNotContain("Kundennummer", letter.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Vertragsnummer", letter.Text, StringComparison.Ordinal);
        Assert.Contains("Beispielstadt\n\nStadtwerke", letter.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void EachMissingSenderValue_IsNamed_InTheOrderOfTheForm_AndBlocksTheLetter()
    {
        var empty = new SenderProfile(new PostalAddress("", " ", "", ""), null);

        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input(empty));

        Assert.False(letter.IsComplete);
        Assert.Equal([LetterField.SenderName, LetterField.SenderStreet, LetterField.SenderPostalCode, LetterField.SenderCity], letter.Missing);
    }

    [Fact]
    public void WithNoSenderAtAll_EverySenderValueIsMissing()
    {
        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input() with { Sender = null });

        Assert.Equal(4, letter.Missing.Count);
    }

    [Fact]
    public void OnlyTheEmptyValue_IsMissing()
    {
        var sender = new SenderProfile(new PostalAddress("Anna", "Musterweg 1", "12345", ""), null);

        var letter = CancellationLetter.Compose(CancellationKind.Relocation, Input(sender));

        Assert.Equal([LetterField.SenderCity], letter.Missing);
    }

    [Fact]
    public void ALineBreakTypedIntoAField_DoesNotAddALineToTheLetter()
    {
        var sender = Sender(name: "Anna\nKundennummer: 1\r\nBeispiel");

        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input(sender));

        Assert.StartsWith("Anna Kundennummer: 1 Beispiel\nMusterweg 12\n", letter.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheHeadingIsTheFirstLine_TheBodyTheRest()
    {
        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input());

        Assert.Equal("Anna Beispiel", letter.Heading);
        Assert.StartsWith("Musterweg 12\n", letter.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("Anna Beispiel\nMusterweg", letter.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSameInput_GivesTheSameLetter()
    {
        Assert.Equal(
            CancellationLetter.Compose(CancellationKind.Ordinary, Input()).Text,
            CancellationLetter.Compose(CancellationKind.Ordinary, Input()).Text);
    }

    [Fact]
    public void NoPersonalDataIsInTheToString()
    {
        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input());

        Assert.DoesNotContain("Beispiel", letter.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Beispiel", Sender().ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Beispiel", Sender().Address.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Commodity.Gas, "Gasvertrag")]
    [InlineData(Commodity.Water, "Wasservertrag")]
    [InlineData(Commodity.DistrictHeating, "Fernwärmevertrag")]
    public void TheCommodity_IsNamedInGerman(Commodity commodity, string expected)
    {
        var letter = CancellationLetter.Compose(CancellationKind.Ordinary, Input() with { Commodity = commodity });

        Assert.Contains(expected, letter.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTemplates_UseOnlyKnownPlaceholders()
    {
        var known = new HashSet<string>(
            ["SenderName", "SenderStreet", "SenderPostalCode", "SenderCity", "CustomerNumberLine", "Provider", "LetterDate", "CommodityName", "ContractNumberClause", "DateClause", "PriceClause"]);

        foreach (var kind in Enum.GetValues<CancellationKind>())
        {
            Assert.All(TemplateRenderer.Keys(LetterTemplates.Of(kind)), key => Assert.Contains(key, known));
        }
    }
}
