using NoMorePaper.Application.Contracts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Tests.Supply.History;

/// <summary>A contract with its meter, tariffs and meter values for the history tests, built step by step.</summary>
internal sealed class HistoryData
{
    public static readonly DateTimeOffset At = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public HistoryData(Commodity commodity = Commodity.Electricity, Unit? meterUnit = null, decimal? kilowattHoursPerCubicMetre = null, bool withMeter = true)
    {
        Owner = Guid.CreateVersion7();
        Contract = UtilityContract.Create(Owner, false, commodity, "Stadtwerke Beispiel", null, At);
        Meter = withMeter
            ? Meter.Create(Contract.Id, commodity, meterUnit ?? CommodityUnits.PriceUnit(commodity), "Z-1", kilowattHoursPerCubicMetre, At)
            : null;
    }

    public Guid Owner { get; }

    public UtilityContract Contract { get; }

    public Meter? Meter { get; }

    public List<Tariff> Tariffs { get; } = [];

    public List<Reading> Readings { get; } = [];

    public ContractBundle Bundle => new(Contract, Meter, Tariffs, Readings);

    /// <summary>A gross tariff entered by hand with a base price per day.</summary>
    public HistoryData Tariff(
        DateOnly from, DateOnly? to, decimal working, decimal basePerDay = 0m, Unit? unit = null, bool fromDocument = false, string currency = "EUR")
    {
        var prices = new TariffPrices(
            new PriceComponent(working, PriceBasis.PerUnit), new PriceComponent(basePerDay, PriceBasis.PerDay), currency, true, null);
        Tariffs.Add(Domain.Supply.Tariff.Create(
            Contract.Id, Contract.Commodity, from, to, unit ?? CommodityUnits.PriceUnit(Contract.Commodity), prices, null,
            fromDocument ? Guid.CreateVersion7() : null, At));
        return this;
    }

    /// <summary>A tariff with any prices.</summary>
    public HistoryData Tariff(DateOnly from, TariffPrices prices, Unit? unit = null)
    {
        Tariffs.Add(Domain.Supply.Tariff.Create(
            Contract.Id, Contract.Commodity, from, null, unit ?? CommodityUnits.PriceUnit(Contract.Commodity), prices, null, null, At));
        return this;
    }

    /// <summary>A meter value entered by hand, or read from a bill (then "to be checked").</summary>
    public HistoryData Reading(DateOnly day, decimal value, bool fromBill = false)
    {
        Readings.Add(Domain.Supply.Reading.Record(
            Meter!.Id, day, value, fromBill ? ReadingSource.Invoice : ReadingSource.Manual, fromBill ? Guid.CreateVersion7() : null, At));
        return this;
    }

    /// <summary>A meter value on the last day of each month from <paramref name="firstMonthEnd"/>, growing by <paramref name="perMonth"/>.</summary>
    public HistoryData MonthEnds(DateOnly firstMonthEnd, int count, decimal start, decimal perMonth)
    {
        var month = new DateOnly(firstMonthEnd.Year, firstMonthEnd.Month, 1);
        for (var i = 0; i < count; i++)
        {
            var current = month.AddMonths(i);
            Reading(current.AddMonths(1).AddDays(-1), start + (perMonth * i));
        }

        return this;
    }
}
