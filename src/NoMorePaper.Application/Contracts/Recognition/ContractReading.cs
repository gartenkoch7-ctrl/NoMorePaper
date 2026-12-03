using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// What the local LLM read from a utility document (M6, ADR-0029), or what <see cref="ContractChecks"/> kept of it.
/// The model's values are untrusted data; only the checked ones are used. A price letter carries its new prices in
/// <see cref="WorkingPrice"/> and <see cref="BasePrice"/> and the previous ones in the <c>Old…</c> values.
/// </summary>
/// <param name="Kind">What the document is.</param>
/// <param name="Commodity">What it supplies; <c>null</c> when it is about none of them.</param>
/// <param name="Provider">The provider that issued it.</param>
/// <param name="ContractNumber">Contract number, else customer number.</param>
/// <param name="MeterNumber">The meter number.</param>
/// <param name="PeriodStart">First day of the billing period.</param>
/// <param name="PeriodEnd">Last day of the billing period.</param>
/// <param name="Consumption">Consumption in the billing period; read, but not stored as a meter value (plan M6, "Messart").</param>
/// <param name="ConsumptionUnit">Unit of <paramref name="Consumption"/>.</param>
/// <param name="MeterValues">Meter values with their day.</param>
/// <param name="WorkingPrice">The (new) price per unit.</param>
/// <param name="BasePrice">The (new) price per day, month or year.</param>
/// <param name="PricesFrom">First day the prices apply.</param>
/// <param name="OldWorkingPrice">A price letter's previous price per unit.</param>
/// <param name="OldBasePrice">A price letter's previous base price.</param>
/// <param name="CancelBy">A price letter's last day to cancel because of the change.</param>
/// <param name="Gross">Whether the prices include VAT; <c>null</c> when not said.</param>
/// <param name="VatPercent">VAT in percent, e.g. 19.</param>
public sealed record ContractReading(
    ContractDocumentKind Kind,
    Commodity? Commodity,
    string? Provider,
    string? ContractNumber,
    string? MeterNumber,
    DateOnly? PeriodStart,
    DateOnly? PeriodEnd,
    decimal? Consumption,
    Unit? ConsumptionUnit,
    IReadOnlyList<MeterValue> MeterValues,
    PrintedPrice? WorkingPrice,
    PrintedPrice? BasePrice,
    DateOnly? PricesFrom,
    PrintedPrice? OldWorkingPrice,
    PrintedPrice? OldBasePrice,
    DateOnly? CancelBy,
    bool? Gross,
    decimal? VatPercent)
{
    /// <summary>A reading of a document with nothing for the stage.</summary>
    public static ContractReading Nothing { get; } = new(
        ContractDocumentKind.Other, null, null, null, null, null, null, null, null, [], null, null, null, null, null, null, null, null);

    /// <summary>Whether it is a bill, price letter or contract of a known commodity.</summary>
    public bool IsUtilityDocument => Kind != ContractDocumentKind.Other && Commodity is not null;

    /// <summary>
    /// Factor that makes the printed prices gross: 1 + VAT for net prices, 1 otherwise. Prices whose VAT is not said
    /// count as gross: bills and price letters to households print gross prices.
    /// </summary>
    /// <returns><c>null</c> for net prices without a VAT rate: they cannot be made gross.</returns>
    public decimal? GrossFactor => Gross != false ? 1m : VatPercent is { } percent ? 1m + (percent / 100m) : null;
}
