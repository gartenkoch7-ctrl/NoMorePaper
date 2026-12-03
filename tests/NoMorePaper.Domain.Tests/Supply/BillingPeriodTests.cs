using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply;

public sealed class BillingPeriodTests
{
    [Theory]
    [InlineData("2027-01-01", "2027-12-31", 365)]
    [InlineData("2028-01-01", "2028-12-31", 366)]
    [InlineData("2028-02-01", "2028-02-29", 29)]
    [InlineData("2027-05-17", "2027-05-17", 1)]
    public void Days_CountBothEnds(string from, string to, int days) =>
        Assert.Equal(days, new BillingPeriod(Day(from), Day(to)).Days);

    [Theory]
    [InlineData("2027-01-01", "2027-12-31")]
    [InlineData("2028-01-01", "2028-12-31")]
    public void YearFraction_OfAFullCalendarYear_IsOne_AlsoInALeapYear(string from, string to) =>
        Assert.Equal(1m, new BillingPeriod(Day(from), Day(to)).YearFraction());

    [Fact]
    public void YearFraction_WeighsEachDayByItsYear()
    {
        Assert.Equal(29m / 366, new BillingPeriod(new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29)).YearFraction());
        Assert.Equal((31m / 365) + (31m / 366), new BillingPeriod(new DateOnly(2027, 12, 1), new DateOnly(2028, 1, 31)).YearFraction());
        Assert.Equal(2m + (1m / 365), new BillingPeriod(new DateOnly(2027, 1, 1), new DateOnly(2029, 1, 1)).YearFraction());
    }

    [Fact]
    public void ABackwardPeriod_IsRejected() =>
        Assert.Throws<ArgumentException>(() => new BillingPeriod(new DateOnly(2027, 1, 2), new DateOnly(2027, 1, 1)));

    [Fact]
    public void PriceComponent_ChargesAPeriod_ByItsBasis()
    {
        var year2027 = new BillingPeriod(new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31));
        var february2028 = new BillingPeriod(new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29));

        Assert.Equal(174m, new PriceComponent(14.50m, PriceBasis.PerMonth).ChargeFor(year2027));
        Assert.Equal(14.5m, new PriceComponent(0.5m, PriceBasis.PerDay).ChargeFor(february2028));
        Assert.Equal(120m * (29m / 366), new PriceComponent(120m, PriceBasis.PerYear).ChargeFor(february2028));
        Assert.Throws<InvalidOperationException>(() => new PriceComponent(0.3m, PriceBasis.PerUnit).ChargeFor(year2027));
        Assert.Throws<ArgumentNullException>(() => new PriceComponent(1m, PriceBasis.PerYear).ChargeFor(null!));
    }

    [Fact]
    public void PriceComponent_KeepsSixDecimals_AndRejectsMore_OrNegative_OrUnknownBases()
    {
        Assert.Equal(0.312345m, new PriceComponent(0.312345m, PriceBasis.PerUnit).Amount);
        _ = new PriceComponent(PriceComponent.MaxAmount, PriceBasis.PerYear);
        Assert.Throws<ArgumentException>(() => new PriceComponent(0.3123456m, PriceBasis.PerUnit));
        Assert.Throws<ArgumentException>(() => new PriceComponent(-0.01m, PriceBasis.PerUnit));
        Assert.Throws<ArgumentException>(() => new PriceComponent(PriceComponent.MaxAmount + 1m, PriceBasis.PerUnit));
        Assert.Throws<ArgumentException>(() => new PriceComponent(1m, (PriceBasis)99));
    }

    private static DateOnly Day(string value) => DateOnly.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
