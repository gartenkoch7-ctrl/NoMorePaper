using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Domain.Supply;

/// <summary>
/// The prices of a <see cref="Tariff"/>: working price per unit and base price per period, kept apart (ADR-0029), in
/// one currency, net or gross. <see cref="Cost"/> and <see cref="EffectivePricePerUnit"/> are always gross.
/// </summary>
public sealed record TariffPrices
{
    /// <summary>Most decimal places of the VAT rate (stored as <c>numeric(5, 4)</c>), e.g. 0.19.</summary>
    public const int VatRateDecimalPlaces = 4;

    /// <summary>Decimal places of a cost: cents.</summary>
    public const int CostDecimalPlaces = 2;

    /// <param name="workingPrice">Price per unit (<see cref="PriceBasis.PerUnit"/>).</param>
    /// <param name="basePrice">Price per day, month or year.</param>
    /// <param name="currency">ISO 4217 code of both prices, e.g. <c>EUR</c>.</param>
    /// <param name="includesVat">Whether both prices include VAT (gross).</param>
    /// <param name="vatRate">VAT as a fraction from 0 to below 1, e.g. 0.19; required for net prices, optional for gross ones.</param>
    /// <exception cref="ArgumentException">A value is invalid, or net prices come without VAT rate.</exception>
    public TariffPrices(PriceComponent workingPrice, PriceComponent basePrice, string currency, bool includesVat, decimal? vatRate)
    {
        ArgumentNullException.ThrowIfNull(workingPrice);
        ArgumentNullException.ThrowIfNull(basePrice);
        if (workingPrice.IsPeriodic)
        {
            throw new ArgumentException("The working price is per unit.", nameof(workingPrice));
        }

        if (!basePrice.IsPeriodic)
        {
            throw new ArgumentException("The base price is per day, month or year.", nameof(basePrice));
        }

        if (vatRate is < 0m or >= 1m || (vatRate is { } rate && decimal.Round(rate, VatRateDecimalPlaces) != rate))
        {
            throw new ArgumentException("A VAT rate from 0 to below 1, at most four decimal places.", nameof(vatRate));
        }

        if (!includesVat && vatRate is null)
        {
            throw new ArgumentException("Net prices need the VAT rate.", nameof(vatRate));
        }

        WorkingPrice = workingPrice;
        BasePrice = basePrice;
        Currency = new Money(0m, currency).Currency;
        IncludesVat = includesVat;
        VatRate = vatRate;
    }

    public PriceComponent WorkingPrice { get; }

    public PriceComponent BasePrice { get; }

    public string Currency { get; }

    public bool IncludesVat { get; }

    public decimal? VatRate { get; }

    /// <summary>Prices times this are gross: 1 when they include VAT, otherwise 1 + VAT rate.</summary>
    public decimal GrossFactor => IncludesVat ? 1m : 1m + VatRate!.Value;

    /// <summary>
    /// Gross cost of <paramref name="consumption"/> units in <paramref name="period"/>: working price × consumption +
    /// base price for the period, rounded to cents (half away from zero, as on a bill).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The consumption is negative.</exception>
    public Money Cost(decimal consumption, BillingPeriod period)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(consumption);
        var gross = NetOrGrossTotal(consumption, period) * GrossFactor;
        return new Money(decimal.Round(gross, CostDecimalPlaces, MidpointRounding.AwayFromZero), Currency);
    }

    /// <summary>
    /// The effective gross price per unit including the base price (ADR-0029): total for the period divided by the
    /// consumption, rounded to four decimal places (a hundredth of a cent), half away from zero.
    /// </summary>
    /// <returns><c>null</c> when nothing was consumed: there is no price per unit then.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The consumption is negative.</exception>
    public decimal? EffectivePricePerUnit(decimal consumption, BillingPeriod period)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(consumption);
        if (consumption == 0m)
        {
            return null;
        }

        var gross = NetOrGrossTotal(consumption, period) * GrossFactor;
        return decimal.Round(gross / consumption, Money.MaxDecimalPlaces, MidpointRounding.AwayFromZero);
    }

    private decimal NetOrGrossTotal(decimal consumption, BillingPeriod period) =>
        (WorkingPrice.Amount * consumption) + BasePrice.ChargeFor(period);
}
