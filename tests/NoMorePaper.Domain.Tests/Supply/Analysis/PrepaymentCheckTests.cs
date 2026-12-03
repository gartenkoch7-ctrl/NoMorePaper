using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Analysis;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply.Analysis;

public sealed class PrepaymentCheckTests
{
    private static readonly BillingPeriod s_year = new(new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31));

    [Theory]
    [InlineData("125", PrepaymentVerdict.TooHigh, "0.25")]
    [InlineData("124.99", PrepaymentVerdict.Fitting, "0.2499")]
    [InlineData("100", PrepaymentVerdict.Fitting, "0")]
    [InlineData("75", PrepaymentVerdict.TooLow, "-0.25")]
    [InlineData("75.01", PrepaymentVerdict.Fitting, "-0.2499")]
    [InlineData("0", PrepaymentVerdict.TooLow, "-1")]
    public void Assess_GivesAHint_FromTheThresholdOn(string monthly, PrepaymentVerdict verdict, string deviation)
    {
        var assessment = PrepaymentCheck.Assess(Eur(monthly), Eur("1200"), s_year);

        Assert.NotNull(assessment);
        Assert.Equal((verdict, Parse(deviation)), (assessment.Verdict, assessment.Deviation));
        Assert.Equal((new Money(Parse(monthly) * 12, "EUR"), Eur("1200")), (assessment.YearlyPrepayment, assessment.YearlyCost));
    }

    [Fact]
    public void Assess_ScalesAShorterBill_ToAYear()
    {
        // Half a leap year (182 of 366 days) for 600 EUR is 1 206.59 EUR a year.
        var half = new BillingPeriod(new DateOnly(2028, 1, 1), new DateOnly(2028, 6, 30));

        var assessment = PrepaymentCheck.Assess(Eur("100"), Eur("600"), half);

        Assert.Equal((PrepaymentVerdict.Fitting, Eur("1206.59")), (assessment!.Verdict, assessment.YearlyCost));
    }

    [Fact]
    public void Assess_UsesTheThresholdOfTheSetting() =>
        Assert.Equal(PrepaymentVerdict.TooHigh, PrepaymentCheck.Assess(Eur("110"), Eur("1200"), s_year, threshold: 0.1m)!.Verdict);

    [Theory]
    [InlineData("0")]
    [InlineData("-50")]
    public void Assess_WithoutCost_HasNothingToCompare(string cost) =>
        Assert.Null(PrepaymentCheck.Assess(Eur("100"), Eur(cost), s_year));

    [Fact]
    public void Assess_RejectsWhatDoesNotFit()
    {
        Assert.Throws<ArgumentException>(() => PrepaymentCheck.Assess(Eur("100"), new Money(1200m, "CHF"), s_year));
        Assert.Throws<ArgumentException>(() => PrepaymentCheck.Assess(Eur("-1"), Eur("1200"), s_year));
        Assert.Throws<ArgumentException>(() => PrepaymentCheck.Assess(Eur("100"), Eur("1200"), s_year, threshold: 0m));
        Assert.Throws<ArgumentException>(() => PrepaymentCheck.Assess(Eur("100"), Eur("1200"), s_year, threshold: PrepaymentCheck.MaxThreshold + 0.01m));
        Assert.Throws<ArgumentNullException>(() => PrepaymentCheck.Assess(null!, Eur("1200"), s_year));
        Assert.Throws<ArgumentNullException>(() => PrepaymentCheck.Assess(Eur("100"), null!, s_year));
        Assert.Throws<ArgumentNullException>(() => PrepaymentCheck.Assess(Eur("100"), Eur("1200"), null!));
    }

    private static Money Eur(string value) => new(Parse(value), "EUR");

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
