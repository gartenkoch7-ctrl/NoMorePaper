using NoMorePaper.Application.Supply.Alerts;
using NoMorePaper.Contracts.Integration.V1;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Server.Supply.Alerts;

/// <summary>From the note use cases to the DTOs of the app and of <c>/api/v1</c>. Pure logic.</summary>
internal static class AlertsMapping
{
    private const decimal Hundred = 100m;

    public static ContractAlertDto ToDto(this ContractAlert alert)
    {
        ArgumentNullException.ThrowIfNull(alert);
        return new ContractAlertDto(alert.Kind.ToDto(), alert.Day, alert.Value, alert.Reference, alert.Ratio, alert.Currency);
    }

    public static AlertSettingsDto ToDto(this AlertSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new AlertSettingsDto(settings.PriceIncrease, settings.HighUsage, settings.Prepayment, settings.HighUsageFactor, settings.PrepaymentThreshold * Hundred);
    }

    public static AlertSettings ToSettings(this AlertSettingsDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        // Out of the decimal range cannot be a valid setting either; the check of the use case refuses it.
        return new AlertSettings(dto.PriceIncrease, dto.HighUsage, dto.Prepayment, dto.HighUsageFactor, dto.PrepaymentPercent / Hundred);
    }

    public static ContractV1Dto ToV1(this IntegrationContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        return new ContractV1Dto(
            contract.Id,
            contract.Commodity.ToV1(),
            contract.Provider,
            contract.CurrentPrice,
            contract.PriceUnit?.ToV1(),
            contract.PriceCurrency,
            contract.YearCost?.Value,
            contract.YearCost?.Currency,
            contract.YearCostEstimated,
            contract.CancellationDate);
    }

    // Spelled out, so renaming a member of the app cannot change what a note or v1 says.
    private static ContractAlertKindDto ToDto(this AlertKind kind) => kind switch
    {
        AlertKind.PriceIncrease => ContractAlertKindDto.PriceIncrease,
        AlertKind.HighUsage => ContractAlertKindDto.HighUsage,
        AlertKind.PrepaymentTooHigh => ContractAlertKindDto.PrepaymentTooHigh,
        AlertKind.PrepaymentTooLow => ContractAlertKindDto.PrepaymentTooLow,
        AlertKind.ReadingDue => ContractAlertKindDto.ReadingDue,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind."),
    };

    private static CommodityV1Dto ToV1(this Commodity commodity) => commodity switch
    {
        Commodity.Electricity => CommodityV1Dto.Electricity,
        Commodity.Gas => CommodityV1Dto.Gas,
        Commodity.Water => CommodityV1Dto.Water,
        Commodity.DistrictHeating => CommodityV1Dto.DistrictHeating,
        _ => throw new ArgumentOutOfRangeException(nameof(commodity), commodity, "Unknown commodity."),
    };

    private static string ToV1(this Unit unit) => unit switch
    {
        Unit.KilowattHour => "kWh",
        Unit.MegawattHour => "MWh",
        Unit.CubicMetre => "m3",
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown unit."),
    };
}
