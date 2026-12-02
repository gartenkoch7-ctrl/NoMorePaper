using System.Text.Json.Nodes;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Infrastructure.Recognition;

/// <summary>
/// JSON schema of the deadline request, passed as <c>format</c> to Ollama, which turns it into a grammar: the
/// answer always has these fields, in this order, and a kind of the fixed list (ADR-0028, F1).
/// </summary>
public static class DeadlineSchema
{
    /// <summary>Units of a span as the prompt names them, in the order of <see cref="RelativeUnit"/>.</summary>
    public static IReadOnlyList<string> UnitNames { get; } = ["Tage", "Wochen", "Monate"];

    /// <summary>A new object for each request, since JSON nodes belong to one parent.</summary>
    public static JsonObject Create()
    {
        var kinds = new JsonArray();
        foreach (var kind in Enum.GetValues<DeadlineKind>())
        {
            kinds.Add(DeadlineTitle.KindName(kind));
        }

        var units = new JsonArray();
        foreach (var unit in UnitNames)
        {
            units.Add(unit);
        }

        // The kind first, then the day as written, then what to do: the model has settled what the deadline is
        // before it copies its day.
        var item = Object(new JsonObject
        {
            ["kind"] = new JsonObject { ["type"] = "string", ["enum"] = kinds },
            ["date"] = NullablePattern("^[0-9]{4}-[0-9]{2}-[0-9]{2}$"),
            ["relative"] = Object(
                new JsonObject
                {
                    ["amount"] = new JsonObject { ["type"] = "integer" },
                    ["unit"] = new JsonObject { ["type"] = "string", ["enum"] = units },
                },
                nullable: true),
            ["time"] = NullablePattern("^[0-9]{2}:[0-9]{2}$"),
            ["what"] = new JsonObject { ["type"] = "string", ["maxLength"] = Deadline.MaxWhatLength },
            ["amount"] = new JsonObject { ["type"] = new JsonArray("number", "null") },
            ["currency"] = NullablePattern("^[A-Z]{3}$"),
        });

        return Object(new JsonObject
        {
            ["deadlines"] = new JsonObject { ["type"] = "array", ["items"] = item, ["maxItems"] = DeadlineChecks.MaxDeadlines },
        });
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

    private static JsonObject NullablePattern(string pattern) =>
        new() { ["type"] = new JsonArray("string", "null"), ["pattern"] = pattern };
}
