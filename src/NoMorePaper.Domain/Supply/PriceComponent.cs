namespace NoMorePaper.Domain.Supply;

/// <summary>
/// One part of a <see cref="Tariff"/>: the working price per unit or the base price per period, in the tariff's
/// currency (ADR-0029: both are kept apart). Bonuses are never a component; the tariff only notes them.
/// </summary>
public sealed record PriceComponent
{
    /// <summary>Most decimal places kept (stored as <c>numeric(18, 6)</c>), e.g. 0.312345 EUR per kWh.</summary>
    public const int MaxDecimalPlaces = 6;

    /// <summary>Largest amount that fits the stored precision.</summary>
    public const decimal MaxAmount = 999_999_999_999.999999m;

    private const int MonthsPerYear = 12;

    /// <exception cref="ArgumentException">The amount is negative, too large or too precise, or the basis is unknown.</exception>
    public PriceComponent(decimal amount, PriceBasis basis)
    {
        if (amount < 0m || amount > MaxAmount || decimal.Round(amount, MaxDecimalPlaces) != amount)
        {
            throw new ArgumentException($"From 0 to {MaxAmount}, at most {MaxDecimalPlaces} decimal places.", nameof(amount));
        }

        if (!Enum.IsDefined(basis))
        {
            throw new ArgumentException("Unknown basis.", nameof(basis));
        }

        Amount = amount;
        Basis = basis;
    }

    public decimal Amount { get; }

    public PriceBasis Basis { get; }

    /// <summary>Whether it is a base price (per day, month or year) rather than a working price.</summary>
    public bool IsPeriodic => Basis != PriceBasis.PerUnit;

    /// <summary>
    /// What a base price comes to for <paramref name="period"/>, unrounded: per day times days; per month and per
    /// year prorated day by day (<see cref="BillingPeriod.YearFraction"/>, a month being a twelfth of a year).
    /// </summary>
    /// <exception cref="InvalidOperationException">It is a working price.</exception>
    public decimal ChargeFor(BillingPeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);
        return Basis switch
        {
            PriceBasis.PerDay => Amount * period.Days,
            PriceBasis.PerMonth => Amount * MonthsPerYear * period.YearFraction(),
            PriceBasis.PerYear => Amount * period.YearFraction(),
            _ => throw new InvalidOperationException("A working price is charged per unit, not per period."),
        };
    }
}
