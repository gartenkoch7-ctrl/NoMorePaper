using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// Turns the checked reading of a utility document and its match into what the stage writes (M6, ADR-0029): a
/// suggested contract with its meter when none fits, the document on the contract as a suggestion, prices as a tariff
/// and meter values as readings, both "to be checked", and an announced price increase with its special cancellation
/// deadline (kind "Kündigung", M5). Consumption alone is never a reading (plan M6, "Messart"). Pure logic.
/// </summary>
public static class ContractPlanner
{
    /// <summary>What the special cancellation deadline says; German like the other recognized descriptions.</summary>
    public const string SpecialCancellationWhat = "Sonderkündigung wegen Preiserhöhung";

    /// <param name="reading">The checked reading (<see cref="ContractChecks"/>).</param>
    /// <param name="context">What was read with the document.</param>
    /// <param name="match">Where it belongs (<see cref="ContractMatcher"/>).</param>
    /// <param name="documentId">The document.</param>
    /// <param name="today">Today's date in UTC; a special cancellation that ended before is not made a deadline.</param>
    /// <param name="at">When the values are read.</param>
    public static ContractPlan Plan(ContractReading reading, ContractContext context, ContractMatch match, Guid documentId, DateOnly today, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(match);
        var nothing = ContractPlan.Nothing(context);
        if (!match.Found || !reading.IsUtilityDocument || (match.Contract is { } existing && existing.Commodity != reading.Commodity))
        {
            return nothing;
        }

        var commodity = reading.Commodity!.Value;
        UtilityContract? created = null;
        Meter? meter = null;
        if (match.IsNew)
        {
            try
            {
                created = UtilityContract.Suggest(context.OwnerId, context.IsPrivate, commodity, reading.Provider!, reading.ContractNumber, at);
                meter = Meter.Create(created.Id, commodity, ContractEdit.MeterUnit(commodity), reading.MeterNumber, null, at);
            }
            catch (ArgumentException)
            {
                return nothing;
            }
        }

        var contractId = created?.Id ?? match.Contract!.Id;
        var meterId = meter?.Id ?? match.Contract!.MeterId;
        var meterUnit = meter?.Unit ?? match.Contract!.MeterUnit;
        var increase = PriceIncreaseDetector.Detect(reading, match.Contract?.Tariffs ?? []);
        var deadline = increase is { } found && found.CancelBy >= today
            ? Deadline.Recognize(documentId, DeadlineKind.Cancellation, found.CancelBy, null, SpecialCancellationWhat, null, at)
            : null;
        return nothing with
        {
            NewContract = created,
            NewMeter = meter,
            ContractId = contractId,
            SuggestLink = context.LinkedContractId is null,
            Tariff = TariffOrNull(reading, contractId, commodity, documentId, at),
            MeterId = meterId,
            MeterUnit = meterUnit,
            MeterValues = meterId is null || meterUnit is null ? [] : MeterValuesIn(reading, commodity, meterUnit.Value),
            Increase = increase,
            SpecialCancellation = deadline,
        };
    }

    // Working and base price together (ADR-0029), from the day they apply: the day the letter names, else the bill's
    // first day. Open-ended: a later tariff takes over from its own first day.
    private static Tariff? TariffOrNull(ContractReading reading, Guid contractId, Commodity commodity, Guid documentId, DateTimeOffset at)
    {
        if (reading is not { WorkingPrice: { } working, BasePrice: { } basePrice } || (reading.PricesFrom ?? reading.PeriodStart) is not { } from)
        {
            return null;
        }

        try
        {
            var gross = reading.Gross != false;
            var vat = reading.VatPercent is { } percent ? decimal.Round(percent / 100m, TariffPrices.VatRateDecimalPlaces) : (decimal?)null;
            var prices = new TariffPrices(
                new PriceComponent(working.Euros, PriceBasis.PerUnit), new PriceComponent(basePrice.Euros, basePrice.Basis), "EUR", gross, vat);
            return Tariff.Create(contractId, commodity, from, null, CommodityUnits.PriceUnit(commodity), prices, null, documentId, at);
        }
        catch (ArgumentException)
        {
            // Net prices without VAT rate, or a value the domain refuses: no tariff rather than a wrong one.
            return null;
        }
    }

    // A value without printed unit counts in the meter's unit only where the commodity's meters have one unit.
    private static List<MeterValue> MeterValuesIn(ContractReading reading, Commodity commodity, Unit meterUnit)
    {
        Unit? only = commodity switch
        {
            Commodity.Electricity => Unit.KilowattHour,
            Commodity.Water => Unit.CubicMetre,
            _ => null,
        };
        return [.. reading.MeterValues.Where(value => (value.Unit ?? only) == meterUnit)];
    }
}
