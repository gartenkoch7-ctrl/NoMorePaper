using System.Globalization;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Check24;

/// <summary>
/// The values of the CHECK24 dialog, apart from the page so they can be tested without a browser. The consumption
/// field always holds kWh: a contract's value in m³ (gas) or MWh is sent once in its own unit, the server converts it,
/// and the answer's kWh fill the field (<see cref="Apply"/>). Until the user types into the field, the note on that
/// conversion stays.
/// </summary>
public sealed class Check24Form
{
    private const string KilowattHourFormat = "#,0.##";

    private readonly decimal? _originalConsumption;
    private readonly UnitDto _originalUnit;
    private readonly decimal? _kilowattHoursPerCubicMetre;
    private bool _conversionPending;

    private Check24Form(CommodityDto commodity, decimal? consumption, UnitDto unit, decimal? kilowattHoursPerCubicMetre, string? postalCode)
    {
        Commodity = commodity;
        _originalConsumption = consumption;
        _originalUnit = unit;
        _kilowattHoursPerCubicMetre = kilowattHoursPerCubicMetre;
        PostalCode = postalCode?.Trim() ?? string.Empty;
    }

    public CommodityDto Commodity { get; set; }

    /// <summary>The consumption field as typed, in kWh; empty while unknown or while the contract's value is converted.</summary>
    public string Consumption { get; private set; } = string.Empty;

    public string PostalCode { get; set; }

    /// <summary>kWh per m³ the field's value was converted with; <c>null</c> when nothing was converted or the user typed since.</summary>
    public decimal? ConvertedWith { get; private set; }

    /// <summary>The conversion used the approximation (10 kWh per m³), so the dialog asks to check it.</summary>
    public bool IsApproximation { get; private set; }

    /// <summary>The consumption field holds something that is not a number.</summary>
    public bool ConsumptionUnreadable { get; private set; }

    /// <param name="consumption">The contract's yearly consumption, <c>null</c> while unknown.</param>
    /// <param name="unit">Unit of <paramref name="consumption"/>.</param>
    /// <param name="kilowattHoursPerCubicMetre">Calorific value × condition factor from the gas bill, if known.</param>
    /// <param name="postalCode">Postcode of the supply point, if known.</param>
    /// <param name="culture">Culture the field is shown in.</param>
    public static Check24Form Start(
        CommodityDto commodity, decimal? consumption, UnitDto unit, decimal? kilowattHoursPerCubicMetre, string? postalCode, CultureInfo culture)
    {
        var form = new Check24Form(commodity, consumption, unit, kilowattHoursPerCubicMetre, postalCode);
        if (consumption is { } value)
        {
            if (unit == UnitDto.KilowattHour)
            {
                form.Consumption = value.ToString(KilowattHourFormat, culture);
            }
            else
            {
                form._conversionPending = true;
            }
        }

        return form;
    }

    /// <summary>The user typed into the consumption field: from now on it is kWh as typed.</summary>
    public void ChangeConsumption(string text)
    {
        Consumption = text;
        _conversionPending = false;
        ConvertedWith = null;
        IsApproximation = false;
        ConsumptionUnreadable = false;
    }

    /// <returns>The request for the server, or <c>null</c> when the consumption field holds no number (see <see cref="ConsumptionUnreadable"/>).</returns>
    public PriceComparisonRequestDto? ToRequest(CultureInfo culture)
    {
        var postalCode = string.IsNullOrWhiteSpace(PostalCode) ? null : PostalCode.Trim();
        if (_conversionPending)
        {
            ConsumptionUnreadable = false;
            return new PriceComparisonRequestDto(Commodity, _originalConsumption, _originalUnit, postalCode, _kilowattHoursPerCubicMetre);
        }

        decimal? consumption = null;
        if (!string.IsNullOrWhiteSpace(Consumption))
        {
            if (!decimal.TryParse(Consumption.Trim(), NumberStyles.Number, culture, out var value))
            {
                ConsumptionUnreadable = true;
                return null;
            }

            consumption = value;
        }

        ConsumptionUnreadable = false;
        return new PriceComparisonRequestDto(Commodity, consumption, UnitDto.KilowattHour, postalCode, null);
    }

    /// <summary>Takes the server's answer to <see cref="ToRequest"/>.</summary>
    /// <returns>
    /// <c>true</c> when the contract's value could not be converted (e.g. water in m³, or a value the server refused):
    /// the field is left empty and the dialog must ask again with the form as it is now.
    /// </returns>
    public bool Apply(PriceComparisonLinkDto link, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (!_conversionPending)
        {
            return false;
        }

        _conversionPending = false;
        if (link.YearlyConsumption is not { } kilowattHours)
        {
            return true;
        }

        Consumption = kilowattHours.ToString(KilowattHourFormat, culture);
        ConvertedWith = link.ConversionFactor;
        IsApproximation = link.IsApproximation;
        return false;
    }
}
