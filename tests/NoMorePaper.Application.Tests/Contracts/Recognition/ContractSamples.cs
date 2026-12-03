using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Tests.Contracts.Recognition;

/// <summary>An invented supplier's bill and price letter, with what a model reads from them.</summary>
internal static class ContractSamples
{
    public const string Provider = "Stadtwerke Musterstadt";

    public const string Bill = """
        Stadtwerke Musterstadt GmbH, Beispielweg 1, 12345 Musterstadt
        Jahresabrechnung Strom, Musterstadt, 01.11.2026
        Vertragsnummer: VN 4711 0815
        Zählernummer: 1ESY 1160 0123 45
        Abrechnungszeitraum: 01.11.2025 bis 31.10.2026
        Zählerstand am 01.11.2025: 12.345 kWh
        Zählerstand am 31.10.2026: 15.595 kWh
        Verbrauch: 3.250 kWh
        Arbeitspreis: 31,20 ct/kWh (brutto)
        Grundpreis: 12,50 EUR/Monat (brutto)
        Alle Preise enthalten 19 % MwSt.
        """;

    public const string PriceLetter = """
        Stadtwerke Musterstadt GmbH, Beispielweg 1, 12345 Musterstadt
        Preisänderung Strom, Musterstadt, 01.11.2026
        Vertragsnummer: VN 4711 0815
        Ab dem 01.01.2027 ändern sich Ihre Preise:
        Arbeitspreis bisher 31,20 ct/kWh, neu 35,90 ct/kWh
        Grundpreis bisher 12,50 EUR/Monat, neu 13,90 EUR/Monat
        Alle Preise brutto inkl. 19 % MwSt.
        Sie können Ihren Vertrag bis zum 31.12.2026 kündigen.
        """;

    public static readonly DateOnly PeriodStart = new(2025, 11, 1);

    public static readonly DateOnly PeriodEnd = new(2026, 10, 31);

    public static readonly DateOnly NewPricesFrom = new(2027, 1, 1);

    public static readonly DateOnly CancelBy = new(2026, 12, 31);

    public static readonly DateTimeOffset At = new(2026, 11, 20, 8, 0, 0, TimeSpan.Zero);

    public static readonly Guid Owner = Guid.CreateVersion7();

    public static ContractReading BillReading { get; } = new(
        ContractDocumentKind.Bill, Commodity.Electricity, Provider, "VN 4711 0815", "1ESY 1160 0123 45", PeriodStart, PeriodEnd,
        3250m, Unit.KilowattHour, [new MeterValue(PeriodStart, 12345m, Unit.KilowattHour), new MeterValue(PeriodEnd, 15595m, Unit.KilowattHour)],
        new PrintedPrice(31.20m, InCents: true, PriceBasis.PerUnit), new PrintedPrice(12.50m, InCents: false, PriceBasis.PerMonth),
        null, null, null, null, Gross: true, VatPercent: 19m);

    public static ContractReading LetterReading { get; } = new(
        ContractDocumentKind.PriceChange, Commodity.Electricity, Provider, "VN 4711 0815", null, null, null, null, null, [],
        new PrintedPrice(35.90m, InCents: true, PriceBasis.PerUnit), new PrintedPrice(13.90m, InCents: false, PriceBasis.PerMonth),
        NewPricesFrom, new PrintedPrice(31.20m, InCents: true, PriceBasis.PerUnit), new PrintedPrice(12.50m, InCents: false, PriceBasis.PerMonth),
        CancelBy, Gross: true, VatPercent: 19m);

    public static ContractCandidate Candidate(
        string provider = Provider, string? number = "VN 4711 0815", ContractState state = ContractState.Active,
        Commodity commodity = Commodity.Electricity, string? meterNumber = null, IReadOnlyList<Tariff>? tariffs = null) =>
        new(Guid.CreateVersion7(), commodity, provider, number, state, Guid.CreateVersion7(), Unit.KilowattHour, meterNumber, tariffs ?? []);

    public static ContractContext Context(params ContractCandidate[] candidates) => new(Provider, Owner, false, null, candidates);

    /// <summary>A gross tariff of the contract from <paramref name="from"/> on.</summary>
    public static Tariff Tariff(Guid contractId, DateOnly from, decimal working, decimal basePerMonth) =>
        Domain.Supply.Tariff.Create(
            contractId, Commodity.Electricity, from, null, Unit.KilowattHour,
            new TariffPrices(new PriceComponent(working, PriceBasis.PerUnit), new PriceComponent(basePerMonth, PriceBasis.PerMonth), "EUR", true, 0.19m),
            null, null, At);
}
