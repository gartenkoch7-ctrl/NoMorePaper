using NoMorePaper.Application.Contracts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Tests.Supply.Alerts;

/// <summary>Contracts with meter, tariff and readings for the tests of the notes. Invented figures only.</summary>
internal static class AlertSamples
{
    public static readonly DateTimeOffset Now = new(2026, 2, 10, 10, 0, 0, TimeSpan.Zero);

    public static readonly DateOnly Today = new(2026, 2, 10);

    public static UtilityContract Contract(Guid owner, bool isPrivate = false, decimal? monthlyPrepayment = null, ContractTerm? term = null)
    {
        var contract = UtilityContract.Create(owner, isPrivate, Commodity.Electricity, "Stadtwerke Beispiel", null, Now);
        contract.SetTerm(term, null, Now);
        contract.SetCosts(monthlyPrepayment is { } value ? new Money(value, "EUR") : null, null, Now);
        return contract;
    }

    public static Tariff Tariff(Guid contractId, DateOnly from, decimal working = 0.30m, decimal basePerMonth = 10m) =>
        NoMorePaper.Domain.Supply.Tariff.Create(
            contractId, Commodity.Electricity, from, null, Unit.KilowattHour,
            new TariffPrices(new PriceComponent(working, PriceBasis.PerUnit), new PriceComponent(basePerMonth, PriceBasis.PerMonth), "EUR", true, null),
            null, null, Now);

    public static Reading Reading(Meter meter, DateOnly day, decimal value) =>
        NoMorePaper.Domain.Supply.Reading.Record(meter.Id, day, value, ReadingSource.Manual, null, Now);

    public static Meter Meter(UtilityContract contract) =>
        NoMorePaper.Domain.Supply.Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, Now);

    /// <summary>A contract that used 10 kWh a day through 2025 (reading at the end of 2024 and 2025): the bill of 2025 is 1215.00 EUR.</summary>
    public static ContractBundle WithBillOf2025(Guid owner, decimal monthlyPrepayment)
    {
        var contract = Contract(owner, monthlyPrepayment: monthlyPrepayment, term: new ContractTerm(new DateOnly(2024, 1, 1), 12, 12));
        var meter = Meter(contract);
        return new ContractBundle(
            contract,
            meter,
            [Tariff(contract.Id, new DateOnly(2024, 1, 1))],
            [Reading(meter, new DateOnly(2024, 12, 31), 0m), Reading(meter, new DateOnly(2025, 12, 31), 3650m)]);
    }

    /// <summary>Daily readings from <paramref name="first"/> on, <paramref name="perDay"/> more each day, and <paramref name="lastDay"/> extra on the last.</summary>
    public static ContractBundle WithDailyReadings(Guid owner, DateOnly first, int days, decimal perDay, decimal lastDay)
    {
        var contract = Contract(owner);
        var meter = Meter(contract);
        var readings = new List<Reading>();
        var value = 0m;
        for (var i = 0; i < days; i++)
        {
            value += i == days - 1 ? lastDay : perDay;
            readings.Add(Reading(meter, first.AddDays(i), value));
        }

        return new ContractBundle(contract, meter, [], readings);
    }
}
