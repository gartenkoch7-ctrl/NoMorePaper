using System.Globalization;
using NoMorePaper.Application.Contracts.Recognition;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>
/// Hit rates of the contract stage per field over the invoice samples: a field counts as expected when the right
/// answer has it, as right when the checked answer of the model has the same value, and as wrong when the checked
/// answer has a value that is not the right one (also where the right answer has none).
/// </summary>
internal sealed class InvoiceScore
{
    private readonly Dictionary<string, (int Expected, int Right, int Wrong)> _fields = [];

    public static IReadOnlyList<string> Fields { get; } =
    [
        "kind", "commodity", "provider", "contract-number", "meter-number", "period", "consumption", "meter-values",
        "working-price", "base-price", "prices-from", "old-working-price", "old-base-price", "cancel-by", "gross", "vat",
    ];

    public (int Expected, int Right, int Wrong) this[string field] => _fields.GetValueOrDefault(field);

    public int Wrong => _fields.Values.Sum(counts => counts.Wrong);

    /// <summary>Hits over all fields.</summary>
    public double Rate => Share(_fields.Values.Sum(counts => counts.Right), _fields.Values.Sum(counts => counts.Expected));

    public double RateOf(string field) => Share(this[field].Right, this[field].Expected);

    /// <summary>Counts one document.</summary>
    /// <param name="found">The model's answer after <see cref="ContractChecks"/>.</param>
    public void Add(InvoiceSample sample, ContractReading found)
    {
        var expected = sample.Expected;
        Count("kind", true, found.Kind == expected.Kind, found.Kind != expected.Kind);
        Count("commodity", expected.Commodity, found.Commodity, (one, other) => one == other);
        Count("provider", expected.Provider, found.Provider, ContractMatcher.SameProvider);
        var numbers = sample.Numbers.Select(ContractChecks.CompactNumber).ToList();
        Count("contract-number", expected.ContractNumber, found.ContractNumber, (_, number) => numbers.Contains(ContractChecks.CompactNumber(number)));
        Count("meter-number", expected.MeterNumber, found.MeterNumber, (one, other) => ContractChecks.CompactNumber(one) == ContractChecks.CompactNumber(other));
        Count("period", Period(expected), Period(found), (one, other) => one == other);
        Count("consumption", Consumption(expected), Consumption(found), (one, other) => one == other);
        Count("meter-values", Values(expected), Values(found), (one, other) => one == other);
        Count("working-price", expected.WorkingPrice?.Euros, found.WorkingPrice?.Euros, (one, other) => one == other);
        Count("base-price", PerYear(expected.BasePrice), PerYear(found.BasePrice), (one, other) => one == other);
        Count("prices-from", expected.PricesFrom, found.PricesFrom, (one, other) => one == other);
        Count("old-working-price", expected.OldWorkingPrice?.Euros, found.OldWorkingPrice?.Euros, (one, other) => one == other);
        Count("old-base-price", PerYear(expected.OldBasePrice), PerYear(found.OldBasePrice), (one, other) => one == other);
        Count("cancel-by", expected.CancelBy, found.CancelBy, (one, other) => one == other);
        Count("gross", expected.Gross, found.Gross, (one, other) => one == other);
        Count("vat", expected.VatPercent, found.VatPercent, (one, other) => one == other);
    }

    public string Summary() => string.Join(
        ", ",
        Fields.Where(field => this[field].Expected > 0 || this[field].Wrong > 0).Select(field =>
            string.Create(CultureInfo.InvariantCulture, $"{field} {this[field].Right}/{this[field].Expected} ({this[field].Wrong} wrong)")));

    private static double Share(int right, int expected) => expected == 0 ? 1d : (double)right / expected;

    private static string? Period(ContractReading reading) =>
        reading.PeriodStart is { } start ? string.Create(CultureInfo.InvariantCulture, $"{start:yyyy-MM-dd}..{reading.PeriodEnd:yyyy-MM-dd}") : null;

    private static string? Consumption(ContractReading reading) =>
        reading.Consumption is { } value ? string.Create(CultureInfo.InvariantCulture, $"{value:0.###} {reading.ConsumptionUnit}") : null;

    private static string? Values(ContractReading reading) => reading.MeterValues.Count == 0
        ? null
        : string.Join(';', reading.MeterValues.OrderBy(value => value.Day).Select(value =>
            string.Create(CultureInfo.InvariantCulture, $"{value.Day:yyyy-MM-dd}={value.Value:0.###}")));

    private static decimal? PerYear(PrintedPrice? price) =>
        price is null ? null
        : price.Basis == NoMorePaper.Domain.Supply.PriceBasis.PerUnit ? price.Euros
        : decimal.Round(ContractChecks.PerYear(price.Euros, price.Basis), 2);

    private void Count<T>(string field, T? expected, T? found, Func<T, T, bool> same)
    {
        var right = expected is not null && found is not null && same(expected, found);
        Count(field, expected is not null, right, found is not null && !right);
    }

    private void Count(string field, bool expected, bool right, bool wrong)
    {
        var (total, hits, misses) = this[field];
        _fields[field] = (total + (expected ? 1 : 0), hits + (right ? 1 : 0), misses + (wrong ? 1 : 0));
    }
}
