using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts.Recognition;

public sealed class ContractPlannerTests
{
    private static readonly Guid s_document = Guid.CreateVersion7();
    private static readonly DateOnly s_today = new(2026, 11, 20);

    [Fact]
    public void Plan_SuggestsANewContract_WithMeter_Tariff_AndMeterValues()
    {
        var context = ContractSamples.Context() with { IsPrivate = true };

        var plan = Plan(ContractSamples.BillReading, context, new ContractMatch(null, true, "new"));

        var contract = plan.NewContract!;
        Assert.Equal(
            (ContractState.Suggested, ContractSamples.Owner, true, Commodity.Electricity, ContractSamples.Provider, "VN 4711 0815"),
            (contract.State, contract.OwnerId, contract.IsPrivate, contract.Commodity, contract.Provider, contract.ContractNumber));
        Assert.Equal((contract.Id, Unit.KilowattHour, "1ESY 1160 0123 45"), (plan.NewMeter!.ContractId, plan.NewMeter.Unit, plan.NewMeter.Number));
        Assert.Equal((contract.Id, true, plan.NewMeter.Id, (Unit?)Unit.KilowattHour), (plan.ContractId, plan.SuggestLink, plan.MeterId, plan.MeterUnit));
        var tariff = plan.Tariff!;
        Assert.Equal(
            (contract.Id, ContractSamples.PeriodStart, (DateOnly?)null, 0.312m, 12.5m, PriceBasis.PerMonth, true, 0.19m, true, (Guid?)s_document),
            (tariff.ContractId, tariff.ValidFrom, tariff.ValidTo, tariff.WorkingPrice.Amount, tariff.BasePrice.Amount, tariff.BasePrice.Basis, tariff.IncludesVat, tariff.VatRate, tariff.NeedsReview, tariff.DocumentId));
        Assert.Equal(ContractSamples.BillReading.MeterValues, plan.MeterValues);
        Assert.Null(plan.Increase);
    }

    [Fact]
    public void Plan_PutsTheValuesOnTheFoundContract_AndItsMeter()
    {
        var found = ContractSamples.Candidate();

        var plan = Plan(ContractSamples.BillReading, ContractSamples.Context(found), new ContractMatch(found, false, "contract-number"));

        Assert.Equal((null, null, (Guid?)found.Id, found.MeterId), (plan.NewContract, plan.NewMeter, plan.ContractId, plan.MeterId));
        Assert.Equal(found.Id, plan.Tariff!.ContractId);
    }

    [Fact]
    public void Plan_DoesNotSuggestTheLinkAgain_ForALinkedDocument()
    {
        var found = ContractSamples.Candidate();
        var context = ContractSamples.Context(found) with { LinkedContractId = found.Id };

        var plan = Plan(ContractSamples.BillReading, context, new ContractMatch(found, false, "linked"));

        Assert.Equal((false, (Guid?)found.Id), (plan.SuggestLink, plan.LinkedContractId));
    }

    [Fact]
    public void Plan_TakesNothing_WithoutMatch_OrForAnotherCommodity()
    {
        var gas = ContractSamples.Candidate(commodity: Commodity.Gas);
        var context = ContractSamples.Context(gas);

        var none = Plan(ContractSamples.BillReading, context, ContractMatch.None);
        var other = Plan(ContractSamples.BillReading, context, new ContractMatch(gas, false, "linked"));

        Assert.Equal(ContractPlan.Nothing(context) with { MeterValues = none.MeterValues }, none);
        Assert.Null(other.ContractId);
    }

    [Fact]
    public void Plan_MakesNoTariff_FromOnePriceOrNetPricesWithoutVat()
    {
        var found = ContractSamples.Candidate();
        var match = new ContractMatch(found, false, "provider");

        Assert.Null(Plan(ContractSamples.BillReading with { BasePrice = null }, ContractSamples.Context(found), match).Tariff);
        Assert.Null(Plan(ContractSamples.BillReading with { Gross = false, VatPercent = null }, ContractSamples.Context(found), match).Tariff);
        Assert.Null(Plan(ContractSamples.BillReading with { PeriodStart = null }, ContractSamples.Context(found), match).Tariff);
    }

    [Fact]
    public void Plan_KeepsOnlyMeterValuesInTheMetersUnit()
    {
        var gas = ContractSamples.Candidate(commodity: Commodity.Gas) with { MeterUnit = Unit.CubicMetre };
        var values = new List<MeterValue> { new(ContractSamples.PeriodStart, 4000m, Unit.CubicMetre), new(ContractSamples.PeriodEnd, 4500m, null) };
        var reading = ContractSamples.BillReading with { Commodity = Commodity.Gas, MeterValues = values };

        var plan = Plan(reading, ContractSamples.Context(gas), new ContractMatch(gas, false, "contract-number"));

        // A gas meter may count m³ or kWh: a value without unit is not taken.
        Assert.Equal([values[0]], plan.MeterValues);
    }

    [Fact]
    public void Plan_TakesAPriceIncrease_WithItsSpecialCancellation()
    {
        var found = ContractSamples.Candidate();

        var plan = Plan(ContractSamples.LetterReading, ContractSamples.Context(found), new ContractMatch(found, false, "contract-number"));

        Assert.Equal(ContractSamples.NewPricesFrom, plan.Increase!.EffectiveFrom);
        var deadline = plan.SpecialCancellation!;
        Assert.Equal(
            (s_document, DeadlineKind.Cancellation, ContractSamples.CancelBy, ContractPlanner.SpecialCancellationWhat, true),
            (deadline.DocumentId, deadline.Kind, deadline.DueDate, deadline.What, deadline.IsAutomatic));
        Assert.Equal(ContractSamples.NewPricesFrom, plan.Tariff!.ValidFrom);
    }

    [Fact]
    public void Plan_MakesNoDeadline_ForASpecialCancellationThatEnded()
    {
        var found = ContractSamples.Candidate();

        var plan = ContractPlanner.Plan(
            ContractSamples.LetterReading, ContractSamples.Context(found), new ContractMatch(found, false, "provider"), s_document,
            new DateOnly(2027, 1, 1), ContractSamples.At);

        Assert.NotNull(plan.Increase);
        Assert.Null(plan.SpecialCancellation);
    }

    private static ContractPlan Plan(ContractReading reading, ContractContext context, ContractMatch match) =>
        ContractPlanner.Plan(reading, context, match, s_document, s_today, ContractSamples.At);
}
