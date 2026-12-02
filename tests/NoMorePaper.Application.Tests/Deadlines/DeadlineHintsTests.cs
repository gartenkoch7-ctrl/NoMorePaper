using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Deadlines;

public sealed class DeadlineHintsTests
{
    [Theory]
    [InlineData("Der Betrag ist zahlbar bis zum 15.12.2026.")]
    [InlineData("Fällig am 15. Dezember")]
    [InlineData("Faellig: 15.12.")]
    [InlineData("Zahlungsziel: 14 Tage netto")]
    [InlineData("Bitte überweisen Sie den Betrag bis 15.12.2026.")]
    [InlineData("Die Kündigungsfrist beträgt drei Monate zum Monatsende.")]
    [InlineData("Ihr Termin: Dienstag, 08.12.2026, 10:30 Uhr")]
    [InlineData("Ablesetermin: Dienstag, 8. Dezember, 8 bis 12 Uhr")]
    [InlineData("Personalausweis gültig bis 03.04.2031")]
    [InlineData("Der Vertrag läuft am 31.12.2026 ab.")]
    [InlineData("Gegen diesen Bescheid kann binnen eines Monats nach Bekanntgabe Widerspruch erhoben werden.")]
    [InlineData("Einspruch innerhalb von 4 Wochen")]
    [InlineData("Bitte reichen Sie die Unterlagen bis zum 10.01.2027 ein, spätestens dann.")]
    [InlineData("Payment is due on December 15, 2026.")]
    [InlineData("Your card expires 12/2027 on 31/12/2027.")]
    [InlineData("Please submit the form within 14 days.")]
    public void HasHints_NeedsASignalWord_AndADateOrASpan(string text) =>
        Assert.True(DeadlineHints.HasHints(text));

    [Theory]
    [InlineData("Vielen Dank für Ihren Einkauf am 01.11.2026. Wir freuen uns auf Ihren nächsten Besuch!")]
    [InlineData("Frist und Termin stehen noch nicht fest.")]
    [InlineData("Sommer-Angebot: 20 % auf alles, nur diese Woche")]
    [InlineData("Terminvereinbarung unter 089 123456, Stand 01.11.2026")]
    [InlineData("")]
    public void HasHints_IsFalse_WithoutSignalWordOrWithoutDate(string text) =>
        Assert.False(DeadlineHints.HasHints(text));

    [Fact]
    public void HasHints_IsTrue_ForAnInvoicePaidByDirectDebit_ThePromptExcludesIt()
    {
        const string text = """
            Stadtwerke München · Rechnung Nr. 4711 vom 01.11.2026
            Rechnungsbetrag: 84,20 EUR, fällig am 15.11.2026.
            Der Betrag wird per SEPA-Lastschrift von Ihrem Konto abgebucht.
            """;

        Assert.True(DeadlineHints.HasHints(text));
    }

    [Theory]
    [InlineData("binnen 14 Tagen", 14, RelativeUnit.Days)]
    [InlineData("innerhalb von 30 Kalendertagen", 30, RelativeUnit.Days)]
    [InlineData("binnen eines Monats", 1, RelativeUnit.Months)]
    [InlineData("innerhalb von zwei Wochen", 2, RelativeUnit.Weeks)]
    [InlineData("within 2 weeks", 2, RelativeUnit.Weeks)]
    [InlineData("within one month", 1, RelativeUnit.Months)]
    [InlineData("in 10 Werktagen", 10, RelativeUnit.Days)]
    [InlineData("drei Monate zum Monatsende", 3, RelativeUnit.Months)]
    public void Spans_ReadDigitsAndNumberWords(string text, int amount, RelativeUnit unit) =>
        Assert.Equal([new RelativeSpan(amount, unit)], DeadlineHints.Spans(text));

    [Theory]
    [InlineData("Tagung am Montag")]
    [InlineData("0 Tage")]
    [InlineData("9999 Monate")]
    [InlineData("Montag")]
    public void Spans_SkipsWhatIsNoSpan(string text) =>
        Assert.Empty(DeadlineHints.Spans(text));

    [Fact]
    public void Excerpts_KeepTheTextAroundSignalWords_AndMarkTheGaps()
    {
        var filler = new string('x', 1000);
        var text = $"Briefkopf {filler} Bitte zahlen Sie bis zum 15.12.2026. {filler} Ihr Termin: 08.12.2026 {filler} Ende";

        var excerpts = DeadlineHints.Excerpts(text);

        Assert.Contains("Bitte zahlen Sie bis zum 15.12.2026.", excerpts, StringComparison.Ordinal);
        Assert.Contains("Ihr Termin: 08.12.2026", excerpts, StringComparison.Ordinal);
        Assert.DoesNotContain("Briefkopf", excerpts, StringComparison.Ordinal);
        Assert.DoesNotContain("Ende", excerpts, StringComparison.Ordinal);
        Assert.Equal(2, excerpts.Split(DeadlineHints.Separator).Length);
        Assert.True(excerpts.Length <= 2 * ((2 * DeadlineHints.Radius) + 40), $"{excerpts.Length} characters");
    }

    [Fact]
    public void Excerpts_JoinOverlappingWindows_AndSeparateDistantOnes()
    {
        var gap = new string('x', 2 * DeadlineHints.Radius);
        var near = DeadlineHints.Excerpts("zahlbar bis 15.12. und fällig am 15.12.");
        var far = DeadlineHints.Excerpts($"zahlbar bis 15.12. {gap} {gap} Frist 15.12.");

        Assert.Equal("zahlbar bis 15.12. und fällig am 15.12.", near);
        Assert.Equal(2, far.Split(DeadlineHints.Separator).Length);
    }

    [Fact]
    public void Excerpts_StayWithinTheLimit_AndAreEmptyWithoutSignalWords()
    {
        var block = "Frist bis 15.12.2026. " + new string('y', 700) + " ";
        var text = string.Concat(Enumerable.Repeat(block, 10));

        Assert.True(DeadlineHints.Excerpts(text).Length <= DeadlineHints.MaxExcerptLength);
        Assert.True(DeadlineHints.Excerpts(text, 100).Length <= 100);
        Assert.Equal(string.Empty, DeadlineHints.Excerpts("Vielen Dank für Ihren Einkauf."));
    }

    [Fact]
    public void Excerpts_CollapseColumnPadding_AndNeverSplitASurrogatePair()
    {
        var excerpts = DeadlineHints.Excerpts("Betrag          84,20 EUR          fällig am 15.12.2026");
        Assert.Equal("Betrag  84,20 EUR  fällig am 15.12.2026", excerpts);

        var emoji = string.Concat(Enumerable.Repeat("😀", 400));
        var cut = DeadlineHints.Excerpts(emoji + " Frist 15.12. " + emoji, 400);
        Assert.False(char.IsHighSurrogate(cut[^1]));
        Assert.False(char.IsLowSurrogate(cut[0]));
    }
}
