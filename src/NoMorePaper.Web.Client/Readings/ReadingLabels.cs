using MudBlazor;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Readings;

/// <summary>
/// Words and symbols of the meter values: every status and every source is shown as a symbol plus a word, never
/// colour alone. The keys are text resources, so the words follow the page's language. Pure logic.
/// </summary>
public static class ReadingLabels
{
    public static string StatusKey(ReadingStatusDto status) => status switch
    {
        ReadingStatusDto.ToCheck => "ReadStatusToCheck",
        ReadingStatusDto.Contradiction => "ReadStatusContradiction",
        _ => "ReadStatusChecked",
    };

    public static string StatusIcon(ReadingStatusDto status) => status switch
    {
        ReadingStatusDto.ToCheck => Icons.Material.Filled.Warning,
        ReadingStatusDto.Contradiction => Icons.Material.Filled.Error,
        _ => Icons.Material.Filled.CheckCircle,
    };

    /// <summary>The CSS modifier of a status pill; the colour only supports the word.</summary>
    public static string StatusClass(ReadingStatusDto status) => status switch
    {
        ReadingStatusDto.ToCheck => "read-status-check",
        ReadingStatusDto.Contradiction => "read-status-conflict",
        _ => "read-status-ok",
    };

    public static string SourceKey(ReadingSourceDto source) => source switch
    {
        ReadingSourceDto.Invoice => "ReadSourceInvoice",
        ReadingSourceDto.Photo => "ReadSourcePhoto",
        ReadingSourceDto.HomeAssistant => "ReadSourceHomeAssistant",
        _ => "ReadSourceManual",
    };

    public static string SourceIcon(ReadingSourceDto source) => source switch
    {
        ReadingSourceDto.Invoice => Icons.Material.Outlined.ReceiptLong,
        ReadingSourceDto.Photo => Icons.Material.Outlined.PhotoCamera,
        ReadingSourceDto.HomeAssistant => Icons.Material.Outlined.Home,
        _ => Icons.Material.Outlined.Edit,
    };

    /// <summary>The unit of a meter as written on it; the same in every language.</summary>
    public static string Unit(UnitDto unit) => unit switch
    {
        UnitDto.CubicMetre => "m³",
        UnitDto.MegawattHour => "MWh",
        _ => "kWh",
    };

    public static string CommodityKey(CommodityDto commodity) => commodity switch
    {
        CommodityDto.Gas => "ReadCommodityGas",
        CommodityDto.Water => "ReadCommodityWater",
        CommodityDto.DistrictHeating => "ReadCommodityDistrictHeating",
        _ => "ReadCommodityElectricity",
    };

    public static string WarningKey(ReadingWarningDto warning) => warning switch
    {
        ReadingWarningDto.LowerThanEarlier => "ReadWarnLower",
        ReadingWarningDto.HigherThanLater => "ReadWarnHigher",
        ReadingWarningDto.UnusuallyLarge => "ReadWarnLarge",
        _ => "ReadWarnNone",
    };

    public static string SensorStatusKey(HaSensorStatusDto status) => status switch
    {
        HaSensorStatusDto.Connected => "HaStatusConnected",
        HaSensorStatusDto.Unreachable => "HaStatusUnreachable",
        HaSensorStatusDto.Rejected => "HaStatusRejected",
        HaSensorStatusDto.SensorMissing => "HaStatusSensorMissing",
        HaSensorStatusDto.NotANumber => "HaStatusNotANumber",
        HaSensorStatusDto.TokenUnreadable => "HaStatusTokenUnreadable",
        _ => "HaStatusNotChecked",
    };

    public static string SensorStatusIcon(HaSensorStatusDto status) => status switch
    {
        HaSensorStatusDto.Connected => Icons.Material.Filled.CheckCircle,
        HaSensorStatusDto.NotChecked => Icons.Material.Filled.Schedule,
        _ => Icons.Material.Filled.Error,
    };
}
