using System.Globalization;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Deadlines;
using Xunit;
using static NoMorePaper.Web.Client.Tests.Deadlines.DeadlineSamples;

namespace NoMorePaper.Web.Client.Tests.Deadlines;

public sealed class DeadlineSentenceTests
{
    private static readonly CultureInfo s_german = CultureInfo.GetCultureInfo("de");
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en");

    [Fact]
    public void Payment_NamesCorrespondentAndAmountInEuro()
    {
        var deadline = Deadline(Today, amount: new MoneyDto(84.2m, "EUR"), correspondent: "Stadtwerke");

        Assert.Equal("Zahlung: Stadtwerke, 84,20 €", DeadlineSentence.For(deadline, "Zahlung", s_german));
        Assert.Equal("Payment: Stadtwerke, 84.20 €", DeadlineSentence.For(deadline, "Payment", s_english));
    }

    [Fact]
    public void Appointment_NamesTheTime()
    {
        var deadline = Deadline(Today, DeadlineKindDto.Appointment, time: new TimeOnly(10, 30), correspondent: "Zahnarzt");

        Assert.Equal("Termin: Zahnarzt, 10:30", DeadlineSentence.For(deadline, "Termin", s_german));
    }

    [Fact]
    public void TimeOfAnotherKind_IsLeftOut()
    {
        var deadline = Deadline(Today, DeadlineKindDto.Payment, time: new TimeOnly(10, 30));

        Assert.Equal("Zahlung", DeadlineSentence.For(deadline, "Zahlung", s_german));
    }

    [Fact]
    public void Description_ComesAfterTheCorrespondent_AndIsTrimmed()
    {
        var deadline = Deadline(Today, DeadlineKindDto.Expiry, what: "  Gültigkeit ", correspondent: "Personalausweis");

        Assert.Equal("Ablauf: Personalausweis, Gültigkeit", DeadlineSentence.For(deadline, "Ablauf", s_german));
    }

    [Fact]
    public void NothingKnown_IsTheKindAlone_BlankPartsAreLeftOut()
    {
        var deadline = Deadline(Today, what: " ", correspondent: "");

        Assert.Equal("Sonstige", DeadlineSentence.For(deadline, "Sonstige", s_german));
    }

    [Fact]
    public void OtherCurrency_KeepsItsCode()
    {
        Assert.Equal("12,50 CHF", DeadlineSentence.Amount(new MoneyDto(12.5m, "CHF"), s_german));
        Assert.Equal("1.234,00 €", DeadlineSentence.Amount(new MoneyDto(1234m, "eur"), s_german));
    }

    [Theory]
    [InlineData(DeadlineKindDto.Payment, "DlKindPayment")]
    [InlineData(DeadlineKindDto.Other, "DlKindOther")]
    public void KindKey_IsTheResourceKey(DeadlineKindDto kind, string key) => Assert.Equal(key, DeadlineSentence.KindKey(kind));
}
