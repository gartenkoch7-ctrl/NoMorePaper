using System.Globalization;
using MudBlazor;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>Resource keys, symbols and number formats of the contract pages. Pure logic.</summary>
public static class ContractLabels
{
    private const decimal CentsPerEuro = 100m;

    public static string CommodityKey(CommodityDto commodity) => "CtCommodity" + commodity;

    public static string StateKey(ContractStateDto state) => "CtState" + state;

    public static string CommoditySymbol(CommodityDto commodity) => commodity switch
    {
        CommodityDto.Electricity => Icons.Material.Outlined.Bolt,
        CommodityDto.Gas => Icons.Material.Outlined.LocalFireDepartment,
        CommodityDto.Water => Icons.Material.Outlined.WaterDrop,
        _ => Icons.Material.Outlined.Thermostat,
    };

    public static string StateSymbol(ContractStateDto state) => state switch
    {
        ContractStateDto.Active => Icons.Material.Outlined.CheckCircle,
        ContractStateDto.Ended => Icons.Material.Outlined.Cancel,
        _ => Icons.Material.Outlined.HelpOutline,
    };

    /// <summary>The key of a number of months, "1 Monat" or "{0} Monate".</summary>
    public static string MonthsKey(int months) => months == 1 ? "CtMonthsOne" : "CtMonths";

    /// <summary>The key of a notice period, e.g. "6 Wochen" or "1 Monat".</summary>
    public static string NoticeKey(NoticePeriodDto notice) => "CtNotice" + notice.Unit + (notice.Value == 1 ? "One" : string.Empty);

    public static string UnitSymbol(UnitDto unit) => unit switch
    {
        UnitDto.KilowattHour => "kWh",
        UnitDto.CubicMetre => "m³",
        _ => "MWh",
    };

    public static string CurrencySymbol(string currency) => currency == "EUR" ? "€" : currency;

    /// <summary>An amount with two decimals and its currency, e.g. "2.184,60 €".</summary>
    public static string Amount(decimal value, string currency, CultureInfo culture) =>
        $"{value.ToString("N2", culture)} {CurrencySymbol(currency)}";

    /// <summary>
    /// The working price as a bill prints it: cents per kWh for euro prices per kWh ("31,2 ct/kWh"), otherwise the
    /// amount per unit ("2,15 €/m³").
    /// </summary>
    public static string WorkingPrice(TariffDto tariff, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(tariff);
        var price = tariff.WorkingPrice.Amount;
        var unit = UnitSymbol(tariff.Unit);
        return tariff is { Currency: "EUR", Unit: UnitDto.KilowattHour }
            ? $"{(price * CentsPerEuro).ToString("0.####", culture)} ct/{unit}"
            : $"{price.ToString("0.00####", culture)} {CurrencySymbol(tariff.Currency)}/{unit}";
    }

    /// <summary>The key of the period a base price is charged for, as a word ("Monat").</summary>
    public static string BasisKey(PriceBasisDto basis) => "CtBasis" + basis;

    /// <summary>The base price with its period, e.g. "14,50 €/Monat"; <paramref name="period"/> is the word of <see cref="BasisKey"/>.</summary>
    public static string BasePrice(TariffDto tariff, string period, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(tariff);
        return $"{tariff.BasePrice.Amount.ToString("N2", culture)} {CurrencySymbol(tariff.Currency)}/{period}";
    }

    /// <summary>A consumption with its unit, e.g. "2.500 kWh".</summary>
    public static string Consumption(decimal value, UnitDto unit, CultureInfo culture) =>
        $"{value.ToString("#,##0.##", culture)} {UnitSymbol(unit)}";
}
