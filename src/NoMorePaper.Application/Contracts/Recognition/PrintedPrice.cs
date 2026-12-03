using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// A price as printed on a bill or letter (M6): the model copies the number and says whether it is in cent or euro,
/// so it never divides by itself; the app converts (<see cref="Euros"/>).
/// </summary>
/// <param name="Amount">The number as printed, e.g. 31.2 for "31,20 ct/kWh".</param>
/// <param name="InCents">Whether <paramref name="Amount"/> is in cent rather than euro.</param>
/// <param name="Basis">Per unit for a working price; per day, month or year for a base price.</param>
public sealed record PrintedPrice(decimal Amount, bool InCents, PriceBasis Basis)
{
    /// <summary>The price in euro, rounded to <see cref="PriceComponent.MaxDecimalPlaces"/> places.</summary>
    public decimal Euros => decimal.Round(InCents ? Amount / 100m : Amount, PriceComponent.MaxDecimalPlaces, MidpointRounding.AwayFromZero);
}
