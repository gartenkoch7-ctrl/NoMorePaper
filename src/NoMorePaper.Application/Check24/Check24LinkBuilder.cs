using System.Globalization;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Check24;

/// <summary>
/// Builds the CHECK24 comparison address from commodity, yearly consumption and postcode only (ADR-0029). The form
/// comes from spike F0 (docs/kb/check24-spike.md); CHECK24 does not promise it, so the tests pin its structure and a
/// change on their side is a change here. NoMorePaper never calls CHECK24 itself: the user's browser opens the address.
/// </summary>
public static class Check24LinkBuilder
{
    /// <summary>Approximate kWh per m³ of natural gas when the bill's calorific value × condition factor is not known.</summary>
    public const decimal ApproximateKilowattHoursPerCubicMetre = 10m;

    /// <summary>
    /// Upper bound of a household's yearly consumption that is still passed on; more is taken for a typing error
    /// (and keeps the value within <see cref="int"/>).
    /// </summary>
    public const int MaxYearlyKilowattHours = 1_000_000;

    /// <summary>
    /// Upper bound of a bill's kWh per m³ (natural gas has about 8 to 12); more is a typing error and could overflow
    /// the conversion.
    /// </summary>
    public const decimal MaxKilowattHoursPerCubicMetre = 100m;

    private const int PostalCodeLength = 5;

    /// <summary>The empty energy comparison: opened when the values for the filled-in address are missing.</summary>
    public static readonly Uri FallbackAddress = new("https://www.check24.de/strom-gas/energievergleich/", UriKind.Absolute);

    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <c>null</c>.</exception>
    public static HandoffLink Build(HandoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var commodity = request.Commodity;
        if (!Enum.IsDefined(commodity))
        {
            return Invalid(commodity, HandoffProblem.Commodity);
        }

        if (PathSegment(commodity) is not { } segment)
        {
            return new HandoffLink(HandoffOutcome.NoComparison, commodity, null, null, null, null, false, null);
        }

        var consumption = Consumption(request);
        if (consumption.Problem is { } consumptionProblem)
        {
            return Invalid(commodity, consumptionProblem);
        }

        var postalCode = string.IsNullOrWhiteSpace(request.PostalCode) ? null : request.PostalCode.Trim();
        if (postalCode is not null && !IsPostalCode(postalCode))
        {
            // The consumption is fine: keep it (converted), so the dialog can show it while the postcode is fixed.
            return new HandoffLink(
                HandoffOutcome.Invalid, commodity, null, consumption.KilowattHours, null, consumption.Factor,
                consumption.IsApproximation, HandoffProblem.PostalCode);
        }

        if (consumption.KilowattHours is not { } kilowattHours || postalCode is null)
        {
            return new HandoffLink(
                HandoffOutcome.Fallback, commodity, FallbackAddress, consumption.KilowattHours, postalCode,
                consumption.Factor, consumption.IsApproximation, null);
        }

        var address = new Uri(
            string.Create(
                CultureInfo.InvariantCulture,
                $"https://energie.check24.de/ergebnis/{segment}/?totalconsumption={kilowattHours}&zipcode={postalCode}"),
            UriKind.Absolute);
        return new HandoffLink(
            HandoffOutcome.Prefilled, commodity, address, kilowattHours, postalCode, consumption.Factor, consumption.IsApproximation, null);
    }

    // Only electricity and gas have a comparison; the path is the commodity, nothing else of the contract.
    private static string? PathSegment(Commodity commodity) => commodity switch
    {
        Commodity.Electricity => "strom",
        Commodity.Gas => "gas",
        _ => null,
    };

    private static ConsumptionResult Consumption(HandoffRequest request)
    {
        if (request.YearlyConsumption is not { } value)
        {
            return new ConsumptionResult(null, null, false, null);
        }

        var unit = request.ConsumptionUnit;
        if (!Enum.IsDefined(unit) || !CommodityUnits.IsAllowed(request.Commodity, unit))
        {
            return new ConsumptionResult(null, null, false, HandoffProblem.Unit);
        }

        if (value <= 0m)
        {
            return new ConsumptionResult(null, null, false, HandoffProblem.Consumption);
        }

        decimal? factor = null;
        if (unit == Unit.CubicMetre)
        {
            if (request.KilowattHoursPerCubicMetre is <= 0m or > MaxKilowattHoursPerCubicMetre)
            {
                return new ConsumptionResult(null, null, false, HandoffProblem.ConversionFactor);
            }

            factor = request.KilowattHoursPerCubicMetre ?? ApproximateKilowattHoursPerCubicMetre;
        }

        // A value far beyond any household (decimal.MaxValue m³ included) is refused before it can overflow.
        if (value > MaxYearlyKilowattHours)
        {
            return new ConsumptionResult(null, null, false, HandoffProblem.Consumption);
        }

        var kilowattHours = Math.Round(
            UnitConversion.Convert(value, unit, Unit.KilowattHour, factor)!.Value, 0, MidpointRounding.AwayFromZero);
        return kilowattHours is < 1m or > MaxYearlyKilowattHours
            ? new ConsumptionResult(null, null, false, HandoffProblem.Consumption)
            : new ConsumptionResult((int)kilowattHours, factor, factor is not null && request.KilowattHoursPerCubicMetre is null, null);
    }

    private static bool IsPostalCode(string value) => value.Length == PostalCodeLength && value.All(char.IsAsciiDigit);

    private static HandoffLink Invalid(Commodity commodity, HandoffProblem problem) =>
        new(HandoffOutcome.Invalid, commodity, null, null, null, null, false, problem);

    private sealed record ConsumptionResult(int? KilowattHours, decimal? Factor, bool IsApproximation, HandoffProblem? Problem);
}
