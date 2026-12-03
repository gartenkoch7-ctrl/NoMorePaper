using System.Globalization;
using System.Text;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// A cancellation letter made from a template (ADR-0029): the text, and the mandatory values that are still missing. A
/// letter with missing values is not offered as PDF. The letter is German, like the household's providers. No LLM is
/// involved; the same input gives the same text. Pure logic.
/// </summary>
/// <param name="Kind">The template used.</param>
/// <param name="Text">The whole letter; its first line (the sender's name) is the heading of the PDF.</param>
/// <param name="Missing">Mandatory values that are empty, in the order of the form.</param>
public sealed record CancellationLetter(CancellationKind Kind, string Text, IReadOnlyList<LetterField> Missing)
{
    /// <summary>
    /// The effective date of the contract's newest price notice, whatever kind the letter is, so the page can say it beside the
    /// price-rise kind; <c>null</c> without a notice. Only the price-rise letter puts it into its text.
    /// </summary>
    public DateOnly? PriceNoticeFrom { get; init; }

    /// <summary>Whether it can become a PDF.</summary>
    public bool IsComplete => Missing.Count == 0;

    /// <summary>The letter's text after its first line (the heading of the PDF).</summary>
    public string Body
    {
        get
        {
            var cut = Text.IndexOf('\n', StringComparison.Ordinal);
            return cut < 0 ? string.Empty : Text[(cut + 1)..].TrimStart('\n');
        }
    }

    /// <summary>The first line of the letter.</summary>
    public string Heading
    {
        get
        {
            var cut = Text.IndexOf('\n', StringComparison.Ordinal);
            return cut < 0 ? Text : Text[..cut];
        }
    }

    // The text holds the sender's address: never in a log line.
    public override string ToString() => nameof(CancellationLetter);

    public static CancellationLetter Compose(CancellationKind kind, LetterInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["SenderName"] = OneLine(input.Sender?.Address.Name),
            ["SenderStreet"] = OneLine(input.Sender?.Address.Street),
            ["SenderPostalCode"] = OneLine(input.Sender?.Address.PostalCode),
            ["SenderCity"] = OneLine(input.Sender?.Address.City),
            ["Provider"] = OneLine(input.Provider),
            ["CommodityName"] = CommodityName(input.Commodity),
            ["LetterDate"] = Date(input.LetterDate),
            ["DateClause"] = input.CancelOn is { } day ? "zum " + Date(day) : "zum nächstmöglichen Zeitpunkt",
        };
        Optional(values, "CustomerNumberLine", OneLine(input.Sender?.CustomerNumber), number => "Kundennummer: " + number);
        Optional(values, "ContractNumberClause", OneLine(input.ContractNumber), number => ", Vertragsnummer " + number);
        Optional(values, "PriceClause", input.PriceIncreaseFrom is { } since ? Date(since) : string.Empty, date => " mit Wirkung zum " + date);

        var rendering = TemplateRenderer.Render(LetterTemplates.Of(kind), values);
        var missing = rendering.Missing
            .Select(key => Enum.TryParse<LetterField>(key, out var field) ? (LetterField?)field : null)
            .OfType<LetterField>()
            .OrderBy(field => field)
            .ToList();
        return new CancellationLetter(kind, rendering.Text, missing);
    }

    private static void Optional(Dictionary<string, string> values, string key, string value, Func<string, string> clause)
    {
        if (value.Length > 0)
        {
            values[key] = clause(value);
        }
    }

    private static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    // A value is one line: a line break typed into a field must not add lines (or fake a clause) to the letter.
    private static string OneLine(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            builder.Append(char.IsControl(c) ? ' ' : c);
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string CommodityName(Commodity commodity) => commodity switch
    {
        Commodity.Electricity => "Strom",
        Commodity.Gas => "Gas",
        Commodity.Water => "Wasser",
        Commodity.DistrictHeating => "Fernwärme",
        _ => throw new ArgumentOutOfRangeException(nameof(commodity), commodity, "Unknown commodity."),
    };
}
