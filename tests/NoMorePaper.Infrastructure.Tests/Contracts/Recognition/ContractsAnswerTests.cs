using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Contracts.Recognition;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

public sealed class ContractsAnswerTests
{
    [Fact]
    public void Parse_ReadsEveryField()
    {
        var reading = ContractsAnswer.Parse("""
            {"documentKind":"Preisänderung","commodity":"Gas","provider":" Erdgas Beispielland ","contractNumber":"5500 1187",
             "meterNumber":"8GZ004471","periodStart":"2025-11-01","periodEnd":"2026-10-31","consumption":1382,"consumptionUnit":"m3",
             "meterReadings":[{"date":"2025-11-01","value":10511,"unit":"m³"},{"date":"2026-10-31","value":11893.5,"unit":null}],
             "workingPrice":{"amount":10.05,"unit":"ct"},"basePrice":{"amount":168,"unit":"EUR","per":"Jahr"},"pricesFrom":"2027-01-01",
             "oldWorkingPrice":{"amount":0.0912,"unit":"EUR"},"oldBasePrice":{"amount":13,"unit":"EUR","per":"Monat"},
             "cancelBy":"2026-12-31","gross":false,"vatPercent":19}
            """);

        Assert.Equal(
            (ContractDocumentKind.PriceChange, Commodity.Gas, "Erdgas Beispielland", "5500 1187", "8GZ004471"),
            (reading.Kind, reading.Commodity, reading.Provider, reading.ContractNumber, reading.MeterNumber));
        Assert.Equal(
            (new DateOnly(2025, 11, 1), new DateOnly(2026, 10, 31), 1382m, Unit.CubicMetre),
            (reading.PeriodStart!.Value, reading.PeriodEnd!.Value, reading.Consumption!.Value, reading.ConsumptionUnit!.Value));
        Assert.Equal(
            [new MeterValue(new DateOnly(2025, 11, 1), 10511m, Unit.CubicMetre), new MeterValue(new DateOnly(2026, 10, 31), 11893.5m, null)],
            reading.MeterValues);
        Assert.Equal(new PrintedPrice(10.05m, true, PriceBasis.PerUnit), reading.WorkingPrice);
        Assert.Equal(new PrintedPrice(168m, false, PriceBasis.PerYear), reading.BasePrice);
        Assert.Equal(new PrintedPrice(0.0912m, false, PriceBasis.PerUnit), reading.OldWorkingPrice);
        Assert.Equal(new PrintedPrice(13m, false, PriceBasis.PerMonth), reading.OldBasePrice);
        Assert.Equal(
            (new DateOnly(2027, 1, 1), new DateOnly(2026, 12, 31), (bool?)false, (decimal?)19m),
            (reading.PricesFrom!.Value, reading.CancelBy!.Value, reading.Gross, reading.VatPercent));
    }

    [Fact]
    public void Parse_LeavesEmpty_WhatIsMissingOrOdd()
    {
        var reading = ContractsAnswer.Parse("""
            {"documentKind":"Rechnung","commodity":"Öl","provider":"  ","contractNumber":42,"periodStart":"01.11.2025",
             "consumption":"3250","consumptionUnit":"Liter","meterReadings":[{"date":"2025-11-01"},"x",{"date":"bad","value":1}],
             "workingPrice":{"amount":31.2,"unit":"Cent"},"basePrice":{"amount":12.5,"unit":"EUR"},"gross":"ja"}
            """);

        Assert.Equal(ContractReading.Nothing with { Kind = ContractDocumentKind.Bill, MeterValues = reading.MeterValues }, reading);
        Assert.Empty(reading.MeterValues);
    }

    [Fact]
    public void Parse_TakesAtMostFourMeterValues()
    {
        var item = """{"date":"2026-01-01","value":1,"unit":"kWh"}""";

        var reading = ContractsAnswer.Parse($$"""{"documentKind":"Rechnung","meterReadings":[{{string.Join(',', Enumerable.Repeat(item, 6))}}]}""");

        Assert.Equal(ContractChecks.MaxMeterValues, reading.MeterValues.Count);
    }

    [Theory]
    [InlineData("""{"documentKind":"Brief"}""")]
    [InlineData("""{"commodity":"Strom"}""")]
    [InlineData("""[]""")]
    [InlineData("""kein JSON""")]
    public void Parse_RefusesAnAnswerWithoutKind(string content) =>
        Assert.Throws<InvalidDataException>(() => ContractsAnswer.Parse(content));

    [Fact]
    public void TheSchema_RequiresEveryField_AndNamesTheLists()
    {
        var schema = ContractsSchema.Create();

        Assert.Equal(18, schema["required"]!.AsArray().Count);
        Assert.Equal(ContractsSchema.KindNames, schema["properties"]!["documentKind"]!["enum"]!.AsArray().Select(node => (string)node!));
        Assert.Equal(ContractChecks.MaxMeterValues, (int)schema["properties"]!["meterReadings"]!["maxItems"]!);
    }
}
