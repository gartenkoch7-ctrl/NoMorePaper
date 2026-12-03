using System.Text.Json.Nodes;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Infrastructure.Contracts.Recognition;

/// <summary>
/// JSON schema of the contract request, passed as <c>format</c> to Ollama, which turns it into a grammar: the answer
/// always has these fields, in this order, and kinds, commodities and units of the fixed lists (M6).
/// </summary>
public static class ContractsSchema
{
    /// <summary>Document kinds as the prompt names them, in the order of <see cref="ContractDocumentKind"/>.</summary>
    public static IReadOnlyList<string> KindNames { get; } = ["Sonstiges", "Rechnung", "Preisänderung", "Vertrag"];

    /// <summary>Commodities as the prompt names them, in the order of <see cref="Commodity"/>.</summary>
    public static IReadOnlyList<string> CommodityNames { get; } = ["Strom", "Gas", "Wasser", "Fernwärme"];

    /// <summary>Units as the prompt names them, in the order of <see cref="Unit"/>.</summary>
    public static IReadOnlyList<string> UnitNames { get; } = ["kWh", "m³", "MWh"];

    /// <summary>Periods of a base price, in the order of <see cref="PriceBasis"/> from per day on.</summary>
    public static IReadOnlyList<string> PeriodNames { get; } = ["Tag", "Monat", "Jahr"];

    /// <summary>Currency units of a printed price: cent or euro.</summary>
    public static IReadOnlyList<string> MoneyUnitNames { get; } = ["ct", "EUR"];

    /// <summary>A new object for each request, since JSON nodes belong to one parent.</summary>
    public static JsonObject Create()
    {
        // Kind and commodity first: the model has settled what the document is before it copies values. The new
        // prices before the old ones, so it does not take the old ones for the current prices.
        var reading = Object(new JsonObject
        {
            ["date"] = DatePattern(nullable: false),
            ["value"] = new JsonObject { ["type"] = "number" },
            ["unit"] = NullableEnum(UnitNames),
        });

        return Object(new JsonObject
        {
            ["documentKind"] = Enum(KindNames),
            ["commodity"] = NullableEnum(CommodityNames),
            ["provider"] = NullableText(UtilityContract.MaxProviderLength),
            ["contractNumber"] = NullableText(UtilityContract.MaxContractNumberLength),
            ["meterNumber"] = NullableText(Meter.MaxNumberLength),
            ["periodStart"] = DatePattern(nullable: true),
            ["periodEnd"] = DatePattern(nullable: true),
            ["consumption"] = new JsonObject { ["type"] = new JsonArray("number", "null") },
            ["consumptionUnit"] = NullableEnum(UnitNames),
            ["meterReadings"] = new JsonObject { ["type"] = "array", ["items"] = reading, ["maxItems"] = ContractChecks.MaxMeterValues },
            ["workingPrice"] = Price(withPeriod: false),
            ["basePrice"] = Price(withPeriod: true),
            ["pricesFrom"] = DatePattern(nullable: true),
            ["oldWorkingPrice"] = Price(withPeriod: false),
            ["oldBasePrice"] = Price(withPeriod: true),
            ["cancelBy"] = DatePattern(nullable: true),
            ["gross"] = new JsonObject { ["type"] = new JsonArray("boolean", "null") },
            ["vatPercent"] = new JsonObject { ["type"] = new JsonArray("number", "null") },
        });
    }

    private static JsonObject Price(bool withPeriod)
    {
        var properties = new JsonObject
        {
            ["amount"] = new JsonObject { ["type"] = "number" },
            ["unit"] = Enum(MoneyUnitNames),
        };
        if (withPeriod)
        {
            properties["per"] = Enum(PeriodNames);
        }

        return Object(properties, nullable: true);
    }

    private static JsonObject Object(JsonObject properties, bool nullable = false)
    {
        var required = new JsonArray();
        foreach (var property in properties)
        {
            required.Add(property.Key);
        }

        return new JsonObject
        {
            ["type"] = nullable ? new JsonArray("object", "null") : JsonValue.Create("object"),
            ["properties"] = properties,
            ["required"] = required,
            ["additionalProperties"] = false,
        };
    }

    private static JsonObject Enum(IReadOnlyList<string> names) =>
        new() { ["type"] = "string", ["enum"] = new JsonArray([.. names.Select(name => JsonValue.Create(name))]) };

    private static JsonObject NullableEnum(IReadOnlyList<string> names)
    {
        var values = new JsonArray([.. names.Select(name => JsonValue.Create(name))]);
        values.Add(null);
        return new JsonObject { ["type"] = new JsonArray("string", "null"), ["enum"] = values };
    }

    private static JsonObject NullableText(int maxLength) =>
        new() { ["type"] = new JsonArray("string", "null"), ["maxLength"] = maxLength };

    private static JsonObject DatePattern(bool nullable) => new()
    {
        ["type"] = nullable ? new JsonArray("string", "null") : JsonValue.Create("string"),
        ["pattern"] = "^[0-9]{4}-[0-9]{2}-[0-9]{2}$",
    };
}
