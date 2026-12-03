using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Supply.Alerts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.Alerts;

/// <summary>The notes of a contract: each kind on its own, the switches, the thresholds, the day, and that nothing is told twice.</summary>
public sealed class ContractAlertRulesTests
{
    private static readonly Guid s_owner = Guid.CreateVersion7();

    private static IReadOnlyList<ContractAlert> Evaluate(ContractBundle bundle, AlertSettings? settings = null, PriceAlertView? price = null, DateOnly? today = null) =>
        ContractAlertRules.Evaluate(bundle, price, settings ?? AlertSettings.Default, today ?? AlertSamples.Today);

    private static PriceAlertView Price(decimal? old = 0.30m, decimal? now = 0.33m) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), new DateOnly(2026, 4, 1), old, now, null, null, null, "EUR", null, null);

    [Fact]
    public void PriceIncrease_IsTold_WithOldAndNewPrice_AndTheChange()
    {
        var alerts = Evaluate(AlertSamples.WithBillOf2025(s_owner, 100m), price: Price());

        var alert = Assert.Single(alerts, found => found.Kind == AlertKind.PriceIncrease);
        Assert.Equal(new ContractAlert(AlertKind.PriceIncrease, new DateOnly(2026, 4, 1), 0.33m, 0.30m, 0.1m, "EUR"), alert);
    }

    [Fact]
    public void PriceIncrease_WithoutWorkingPrices_IsStillTold_WithoutFigures()
    {
        var alerts = Evaluate(AlertSamples.WithBillOf2025(s_owner, 100m), price: Price(null, null));

        var alert = Assert.Single(alerts, found => found.Kind == AlertKind.PriceIncrease);
        Assert.Equal((null, null, null), (alert.Value, alert.Reference, alert.Ratio));
    }

    [Fact]
    public void PriceIncrease_IsNoMoreTold_OnceItsWindowAfterTheNewPricesIsOver()
    {
        var bundle = AlertSamples.WithBillOf2025(s_owner, 100m);
        var lastDay = new DateOnly(2026, 4, 1).AddDays(PriceAlertView.ShownDaysAfterEffective);

        Assert.Contains(Evaluate(bundle, price: Price(), today: lastDay), found => found.Kind == AlertKind.PriceIncrease);
        Assert.DoesNotContain(Evaluate(bundle, price: Price(), today: lastDay.AddDays(1)), found => found.Kind == AlertKind.PriceIncrease);
    }

    [Fact]
    public void PriceIncrease_SwitchedOff_IsNotTold()
    {
        var alerts = Evaluate(AlertSamples.WithBillOf2025(s_owner, 100m), AlertSettings.Default with { PriceIncrease = false }, Price());

        Assert.DoesNotContain(alerts, found => found.Kind == AlertKind.PriceIncrease);
    }

    [Fact]
    public void HighUsage_IsTold_ForTheNewestHighDay()
    {
        var bundle = AlertSamples.WithDailyReadings(s_owner, new DateOnly(2026, 1, 20), 22, 10m, 50m);

        var alert = Assert.Single(Evaluate(bundle), found => found.Kind == AlertKind.HighUsage);

        Assert.Equal((new DateOnly(2026, 2, 10), 50m, 10m, 5m), (alert.Day, alert.Value, alert.Reference, alert.Ratio));
    }

    [Fact]
    public void HighUsage_BelowTheChosenFactor_OrSwitchedOff_IsNotTold()
    {
        var bundle = AlertSamples.WithDailyReadings(s_owner, new DateOnly(2026, 1, 20), 22, 10m, 50m);

        Assert.DoesNotContain(Evaluate(bundle, AlertSettings.Default with { HighUsageFactor = 6m }), found => found.Kind == AlertKind.HighUsage);
        Assert.DoesNotContain(Evaluate(bundle, AlertSettings.Default with { HighUsage = false }), found => found.Kind == AlertKind.HighUsage);
    }

    [Fact]
    public void HighUsage_LongAgo_IsHistory_NotNews()
    {
        var bundle = AlertSamples.WithDailyReadings(s_owner, new DateOnly(2026, 1, 20), 22, 10m, 50m);

        var alerts = Evaluate(bundle, today: AlertSamples.Today.AddDays(ContractAlertRules.HighUsageLookbackDays + 1));

        Assert.DoesNotContain(alerts, found => found.Kind == AlertKind.HighUsage);
    }

    [Fact]
    public void HighUsage_WithSeveralHighDays_IsTold_Once()
    {
        var contract = AlertSamples.Contract(s_owner);
        var meter = AlertSamples.Meter(contract);
        var readings = new List<Reading>();
        var value = 0m;
        for (var i = 0; i < 24; i++)
        {
            value += i is 21 or 23 ? 60m : 10m;
            readings.Add(AlertSamples.Reading(meter, new DateOnly(2026, 1, 18).AddDays(i), value));
        }

        var alerts = Evaluate(new ContractBundle(contract, meter, [], readings), today: new DateOnly(2026, 2, 10));

        Assert.Single(alerts, found => found.Kind == AlertKind.HighUsage);
    }

    [Theory]
    [InlineData(150, AlertKind.PrepaymentTooHigh)]
    [InlineData(50, AlertKind.PrepaymentTooLow)]
    public void Prepayment_FarFromTheLastBill_IsTold(int monthly, AlertKind kind)
    {
        var alerts = Evaluate(AlertSamples.WithBillOf2025(s_owner, monthly));

        var alert = Assert.Single(alerts, found => found.Kind is AlertKind.PrepaymentTooHigh or AlertKind.PrepaymentTooLow);

        Assert.Equal(kind, alert.Kind);
        Assert.Equal((monthly * 12m, 1215m, "EUR"), (alert.Value, alert.Reference, alert.Currency));
        Assert.True(Math.Abs(alert.Ratio!.Value) > 0.25m);
    }

    [Fact]
    public void Prepayment_CloseToTheLastBill_IsNotTold()
    {
        Assert.DoesNotContain(Evaluate(AlertSamples.WithBillOf2025(s_owner, 100m)), found => found.Kind is AlertKind.PrepaymentTooHigh or AlertKind.PrepaymentTooLow);
    }

    [Fact]
    public void Prepayment_ByTheChosenThreshold_AndSwitch()
    {
        var bundle = AlertSamples.WithBillOf2025(s_owner, 120m);

        Assert.Contains(Evaluate(bundle, AlertSettings.Default with { PrepaymentThreshold = 0.10m }), found => found.Kind == AlertKind.PrepaymentTooHigh);
        Assert.DoesNotContain(Evaluate(bundle), found => found.Kind == AlertKind.PrepaymentTooHigh);
        Assert.DoesNotContain(
            Evaluate(bundle, AlertSettings.Default with { PrepaymentThreshold = 0.10m, Prepayment = false }), found => found.Kind == AlertKind.PrepaymentTooHigh);
    }

    [Fact]
    public void Prepayment_WithoutABill_OrWithoutAPrepayment_IsNotTold()
    {
        var withoutBill = new ContractBundle(AlertSamples.Contract(s_owner, monthlyPrepayment: 150m), null, [], []);
        var withoutPrepayment = AlertSamples.WithBillOf2025(s_owner, 150m) with { Contract = AlertSamples.Contract(s_owner) };

        Assert.Empty(Evaluate(withoutBill));
        Assert.DoesNotContain(Evaluate(withoutPrepayment), found => found.Kind is AlertKind.PrepaymentTooHigh or AlertKind.PrepaymentTooLow);
    }

    [Fact]
    public void ReadingDue_WithoutATerm_IsTold_FromTwoWeeksBeforeTheEndOfTheYear()
    {
        var bundle = new ContractBundle(AlertSamples.Contract(s_owner), null, [], []);

        var alert = Assert.Single(Evaluate(bundle, today: new DateOnly(2026, 12, 20)));

        Assert.Equal(new ContractAlert(AlertKind.ReadingDue, new DateOnly(2026, 12, 31), null, null, null, null), alert);
        Assert.Empty(Evaluate(bundle, today: new DateOnly(2026, 12, 3)));
    }

    [Fact]
    public void ReadingDue_FollowsTheTermsAnniversary()
    {
        var contract = AlertSamples.Contract(s_owner, term: new ContractTerm(new DateOnly(2024, 7, 1), 12, 12));
        var bundle = new ContractBundle(contract, null, [], []);

        var alert = Assert.Single(Evaluate(bundle, today: new DateOnly(2026, 6, 25)));

        Assert.Equal(new DateOnly(2026, 7, 1), alert.Day);
    }

    [Fact]
    public void ReadingDue_IsNotTold_WhenTheMeterWasReadInTheLeadTime()
    {
        var contract = AlertSamples.Contract(s_owner);
        var meter = AlertSamples.Meter(contract);
        var bundle = new ContractBundle(contract, meter, [], [AlertSamples.Reading(meter, new DateOnly(2026, 12, 19), 100m)]);

        Assert.Empty(Evaluate(bundle, today: new DateOnly(2026, 12, 20)));
    }

    [Fact]
    public void ReadingDue_HasNoSwitch_ItIsADate()
    {
        var bundle = new ContractBundle(AlertSamples.Contract(s_owner), null, [], []);
        var allOff = new AlertSettings(false, false, false, 3m, 0.25m);

        Assert.Single(Evaluate(bundle, allOff, today: new DateOnly(2026, 12, 20)));
    }

    [Fact]
    public void ASuggestedOrEndedContract_HasNoNotes()
    {
        var suggested = UtilityContract.Suggest(s_owner, false, Commodity.Electricity, "Vorschlag", null, AlertSamples.Now);
        var ended = AlertSamples.Contract(s_owner);
        ended.End(new DateOnly(2026, 1, 31), AlertSamples.Now);

        Assert.Empty(Evaluate(new ContractBundle(suggested, null, [], []), price: Price(), today: new DateOnly(2026, 12, 20)));
        Assert.Empty(Evaluate(new ContractBundle(ended, null, [], []), price: Price(), today: new DateOnly(2026, 12, 20)));
    }

    [Fact]
    public void SameContractAndDay_GiveTheSameNotes_AtMostOnePerKind()
    {
        var bundle = AlertSamples.WithBillOf2025(s_owner, 150m);

        var first = Evaluate(bundle, price: Price(), today: new DateOnly(2026, 12, 20));
        var second = Evaluate(bundle, price: Price(), today: new DateOnly(2026, 12, 20));

        Assert.Equal(first, second);
        Assert.Equal(first.Count, first.Select(alert => alert.Kind).Distinct().Count());
    }
}
