using System.Globalization;
using System.Text.Json;
using NoMorePaper.Infrastructure.Contracts.Recognition;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>
/// The invented bills, price letters and contracts of <c>Contracts/Recognition/Invoices</c> (no real provider, no real
/// data) with the right answer of the model for each (<c>expected.json</c>). The same set for the checks alone and for
/// the measurement with a real Ollama.
/// </summary>
internal static class InvoiceSamples
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Contracts", "Recognition", "Invoices");

    public static IReadOnlyList<InvoiceSample> Load()
    {
        using var expected = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "expected.json")));
        return [.. expected.RootElement.GetProperty("documents").EnumerateObject().Select(sample => new InvoiceSample(
            sample.Name,
            File.ReadAllText(Path.Combine(Folder, sample.Name)),
            sample.Value.GetProperty("correspondent").GetString(),
            DateOnly.ParseExact(sample.Value.GetProperty("documentDate").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            sample.Value.GetProperty("hints").GetBoolean(),
            [.. sample.Value.GetProperty("numbers").EnumerateArray().Select(number => number.GetString()!)],
            ContractsAnswer.Parse(sample.Value.GetProperty("answer").GetRawText())))];
    }
}
