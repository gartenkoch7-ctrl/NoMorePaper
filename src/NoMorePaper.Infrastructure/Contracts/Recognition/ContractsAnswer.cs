using System.Globalization;
using System.Text.Json;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Infrastructure.Contracts.Recognition;

/// <summary>
/// Reads the model's answer to the contract request (<see cref="ContractsSchema"/>) into a <see cref="ContractReading"/>.
/// The grammar fixes the form, not the values: a value of the wrong type, out of range or not on the lists becomes
/// empty, and <see cref="ContractChecks"/> decides what is kept. Pure logic.
/// </summary>
public static class ContractsAnswer
{
    /// <exception cref="InvalidDataException">The answer is no JSON object with a document kind.</exception>
    public static ContractReading Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            using var json = JsonDocument.Parse(content);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Index(ContractsSchema.KindNames, Text(root, "documentKind")) is not { } kind)
            {
                throw new InvalidDataException("The answer lacks the document kind.");
            }

            return new ContractReading(
                (ContractDocumentKind)kind,
                Index(ContractsSchema.CommodityNames, Text(root, "commodity")) is { } commodity ? (Commodity)commodity : null,
                Text(root, "provider"),
                Text(root, "contractNumber"),
                Text(root, "meterNumber"),
                Day(Text(root, "periodStart")),
                Day(Text(root, "periodEnd")),
                Number(root, "consumption"),
                UnitOf(Text(root, "consumptionUnit")),
                MeterValues(root),
                Price(root, "workingPrice", withPeriod: false),
                Price(root, "basePrice", withPeriod: true),
                Day(Text(root, "pricesFrom")),
                Price(root, "oldWorkingPrice", withPeriod: false),
                Price(root, "oldBasePrice", withPeriod: true),
                Day(Text(root, "cancelBy")),
                root.TryGetProperty("gross", out var gross) && gross.ValueKind is JsonValueKind.True or JsonValueKind.False ? gross.GetBoolean() : null,
                Number(root, "vatPercent"));
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The answer is no JSON.", exception);
        }
    }

    private static List<MeterValue> MeterValues(JsonElement root)
    {
        if (!root.TryGetProperty("meterReadings", out var readings) || readings.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var values = new List<MeterValue>();
        foreach (var item in readings.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object).Take(ContractChecks.MaxMeterValues))
        {
            if (Day(Text(item, "date")) is { } day && Number(item, "value") is { } value)
            {
                values.Add(new MeterValue(day, value, UnitOf(Text(item, "unit"))));
            }
        }

        return values;
    }

    private static PrintedPrice? Price(JsonElement root, string name, bool withPeriod)
    {
        if (!root.TryGetProperty(name, out var price) || price.ValueKind != JsonValueKind.Object
            || Number(price, "amount") is not { } amount || Index(ContractsSchema.MoneyUnitNames, Text(price, "unit")) is not { } money)
        {
            return null;
        }

        if (!withPeriod)
        {
            return new PrintedPrice(amount, money == 0, PriceBasis.PerUnit);
        }

        // Per day, month or year: the basis after PerUnit.
        return Index(ContractsSchema.PeriodNames, Text(price, "per")) is { } period
            ? new PrintedPrice(amount, money == 0, (PriceBasis)(period + 1))
            : null;
    }

    private static Unit? UnitOf(string? name)
    {
        // OCR and models write "m3" for "m³".
        var unit = Index(ContractsSchema.UnitNames, name is "m3" or "M3" ? "m³" : name);
        return unit is { } index ? (Unit)index : null;
    }

    private static int? Index(IReadOnlyList<string> names, string? name)
    {
        if (name is null)
        {
            return null;
        }

        for (var index = 0; index < names.Count; index++)
        {
            if (string.Equals(names[index], name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return null;
    }

    private static DateOnly? Day(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static decimal? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) ? number : null;

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { } text
            && !string.IsNullOrWhiteSpace(text)
            ? text.Trim()
            : null;
}
