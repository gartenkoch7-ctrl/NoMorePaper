using NoMorePaper.Application.Check24;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Server.Check24;

/// <summary>Maps the CHECK24 request and link between Contracts and Application; enums by member, never by number.</summary>
internal static class Check24Mapping
{
    /// <returns>The request, or <c>null</c> when the commodity or the unit is unknown.</returns>
    public static HandoffRequest? ToDomain(this PriceComparisonRequestDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (ToDomain(dto.Commodity) is not { } commodity || ToDomain(dto.ConsumptionUnit) is not { } unit)
        {
            return null;
        }

        return new HandoffRequest(commodity, dto.YearlyConsumption, unit, dto.PostalCode, dto.KilowattHoursPerCubicMetre);
    }

    public static PriceComparisonLinkDto ToDto(this HandoffLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return new PriceComparisonLinkDto(
            ToDto(link.Outcome), ToDto(link.Commodity), link.Address, link.YearlyKilowattHours, link.PostalCode,
            link.ConversionFactor, link.IsApproximation, link.Problem is { } problem ? ToDto(problem) : null);
    }

    private static Commodity? ToDomain(CommodityDto commodity) => commodity switch
    {
        CommodityDto.Electricity => Commodity.Electricity,
        CommodityDto.Gas => Commodity.Gas,
        CommodityDto.Water => Commodity.Water,
        CommodityDto.DistrictHeating => Commodity.DistrictHeating,
        _ => null,
    };

    private static Unit? ToDomain(UnitDto unit) => unit switch
    {
        UnitDto.KilowattHour => Unit.KilowattHour,
        UnitDto.CubicMetre => Unit.CubicMetre,
        UnitDto.MegawattHour => Unit.MegawattHour,
        _ => null,
    };

    private static CommodityDto ToDto(Commodity commodity) => commodity switch
    {
        Commodity.Electricity => CommodityDto.Electricity,
        Commodity.Gas => CommodityDto.Gas,
        Commodity.Water => CommodityDto.Water,
        Commodity.DistrictHeating => CommodityDto.DistrictHeating,
        _ => throw new ArgumentOutOfRangeException(nameof(commodity), commodity, "Unknown commodity."),
    };

    private static PriceComparisonOutcomeDto ToDto(HandoffOutcome outcome) => outcome switch
    {
        HandoffOutcome.Prefilled => PriceComparisonOutcomeDto.Prefilled,
        HandoffOutcome.Fallback => PriceComparisonOutcomeDto.Fallback,
        HandoffOutcome.NoComparison => PriceComparisonOutcomeDto.NoComparison,
        HandoffOutcome.Invalid => PriceComparisonOutcomeDto.Invalid,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown outcome."),
    };

    private static PriceComparisonProblemDto ToDto(HandoffProblem problem) => problem switch
    {
        HandoffProblem.Commodity => PriceComparisonProblemDto.Commodity,
        HandoffProblem.Consumption => PriceComparisonProblemDto.Consumption,
        HandoffProblem.Unit => PriceComparisonProblemDto.Unit,
        HandoffProblem.ConversionFactor => PriceComparisonProblemDto.ConversionFactor,
        HandoffProblem.PostalCode => PriceComparisonProblemDto.PostalCode,
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, "Unknown problem."),
    };
}
