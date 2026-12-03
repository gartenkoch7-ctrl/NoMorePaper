using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// Finds an announced price increase in a price letter (M6, ADR-0029): new prices from a day on that are higher than
/// the previous ones, the working price or the base price (compared per year). The previous prices are the letter's,
/// else those of the contract's tariff that applies the day before. Everything is compared gross. Without a previous
/// price there is nothing to compare, and nothing is raised. Pure logic.
/// </summary>
/// <remarks>
/// The special cancellation runs until the day the letter names; when it names none, until the day before the new
/// prices apply (assumption after § 41 EnWG: a change may be cancelled until it takes effect; no legal advice).
/// </remarks>
public static class PriceIncreaseDetector
{
    /// <param name="reading">The checked reading of the document (<see cref="ContractChecks"/>).</param>
    /// <param name="tariffs">The tariffs of the contract it belongs to.</param>
    /// <returns>The increase; <c>null</c> when the document announces none.</returns>
    public static PriceIncrease? Detect(ContractReading reading, IReadOnlyList<Tariff> tariffs)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(tariffs);
        if (reading.Kind != ContractDocumentKind.PriceChange || reading.PricesFrom is not { } from || reading.GrossFactor is not { } factor
            || (reading.WorkingPrice is null && reading.BasePrice is null))
        {
            return null;
        }

        var previous = tariffs.Where(tariff => tariff.ValidFrom < from && tariff.IsValidOn(from.AddDays(-1))).MaxBy(tariff => tariff.ValidFrom);
        var newWorking = Gross(reading.WorkingPrice?.Euros, factor);
        var oldWorking = reading.OldWorkingPrice is { } oldPrinted ? Gross(oldPrinted.Euros, factor)
            : previous is null ? null : Gross(previous.WorkingPrice.Amount, previous.Prices.GrossFactor);

        var newBase = reading.BasePrice is { } newPrinted ? new BaseAmount(Gross(newPrinted.Euros, factor)!.Value, newPrinted.Basis) : null;
        var oldBase = reading.OldBasePrice is { } oldBasePrinted ? new BaseAmount(Gross(oldBasePrinted.Euros, factor)!.Value, oldBasePrinted.Basis)
            : previous is null ? null : new BaseAmount(Gross(previous.BasePrice.Amount, previous.Prices.GrossFactor)!.Value, previous.BasePrice.Basis);

        var workingRises = newWorking > oldWorking;
        var baseRises = newBase is not null && oldBase is not null && newBase.PerYear > oldBase.PerYear;
        if (!workingRises && !baseRises)
        {
            return null;
        }

        var basis = newBase?.Basis ?? oldBase?.Basis;
        return new PriceIncrease(
            from,
            oldWorking,
            newWorking,
            oldBase is not null && basis is { } target ? oldBase.In(target) : null,
            newBase?.Amount,
            basis,
            reading.CancelBy ?? from.AddDays(-1));
    }

    private static decimal? Gross(decimal? amount, decimal factor) =>
        amount is { } value ? Round(value * factor) : null;

    private static decimal Round(decimal value) => decimal.Round(value, PriceComponent.MaxDecimalPlaces, MidpointRounding.AwayFromZero);

    private sealed record BaseAmount(decimal Amount, PriceBasis Basis)
    {
        public decimal PerYear => ContractChecks.PerYear(Amount, Basis);

        // The same price per another period, e.g. 120 per year as 10 per month.
        public decimal In(PriceBasis basis) => basis == Basis ? Amount : Round(PerYear / ContractChecks.PerYear(1m, basis));
    }
}
