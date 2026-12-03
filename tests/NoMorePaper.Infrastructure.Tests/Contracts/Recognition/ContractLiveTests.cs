using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Infrastructure.Contracts.Recognition;
using NoMorePaper.Infrastructure.Recognition;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>
/// The measurement of the contract stage over the invented invoice samples against a real Ollama with the model
/// already loaded, only when <c>NOMOREPAPER_TEST_OLLAMA</c> names its address; skipped otherwise, also in CI. Never
/// downloads the model. The thresholds are the measured rates of M6 less a margin (docs/kb/erkennung.md).
/// </summary>
public sealed class ContractLiveTests
{
    private const string EndpointVariable = "NOMOREPAPER_TEST_OLLAMA";

    // Least share of right values per field, and most wrong values over all documents. Measured in M6 with
    // ministral-3:8b: every field right except the gas consumption (m³ instead of kWh, 1 wrong).
    private static readonly Dictionary<string, double> s_minimumRates = new()
    {
        ["kind"] = 0.9,
        ["commodity"] = 0.85,
        ["contract-number"] = 0.85,
        ["period"] = 0.8,
        ["consumption"] = 0.75,
        ["meter-values"] = 0.8,
        ["working-price"] = 0.85,
        ["base-price"] = 0.85,
    };

    private const double MinimumOverallRate = 0.9;
    private const int MaximumWrong = 2;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheInvoiceSamples_AreReadWellEnough()
    {
        var endpoint = Environment.GetEnvironmentVariable(EndpointVariable);
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint), $"Set {EndpointVariable} to run against a real Ollama.");
        var settings = new OllamaSettings(new Uri(endpoint!.TrimEnd('/') + "/"), OllamaSettings.DefaultModel, OllamaSettings.DefaultTimeout, 4);
        using var assessor = new OllamaContractAssessor(
            new HttpClient { BaseAddress = settings.Endpoint, Timeout = Timeout.InfiniteTimeSpan },
            settings,
            new LlmGate(TimeProvider.System, NullLogger<LlmGate>.Instance),
            TimeProvider.System,
            NullLogger<OllamaContractAssessor>.Instance);

        var score = new InvoiceScore();
        var durations = new List<double>();
        foreach (var sample in InvoiceSamples.Load())
        {
            var found = ContractReading.Nothing;
            if (ContractHints.HasHints(sample.Text))
            {
                var watch = Stopwatch.StartNew();
                var reading = await assessor.AssessAsync(ContractHints.Excerpts(sample.Text), sample.Correspondent, sample.DocumentDate, Ct);
                durations.Add(watch.Elapsed.TotalSeconds);
                found = ContractChecks.Apply(reading, sample.Text).Checked;
                TestContext.Current.TestOutputHelper?.WriteLine($"{sample.Name}: model {reading} {string.Join(", ", reading.MeterValues)}");
            }

            // What the stage takes: nothing from a document that is no bill, price letter or contract of a utility.
            if (!found.IsUtilityDocument)
            {
                found = ContractReading.Nothing with { Kind = found.Kind };
            }

            score.Add(sample, found);
        }

        durations.Sort();
        var summary = string.Create(
            CultureInfo.InvariantCulture,
            $"{score.Rate:P0} of the values right, {score.Wrong} wrong, median {durations[durations.Count / 2]:F1} s per document; {score.Summary()}");
        TestContext.Current.SendDiagnosticMessage(summary);
        Assert.True(score.Rate >= MinimumOverallRate, "Too few values right: " + summary);
        Assert.True(score.Wrong <= MaximumWrong, "Too many wrong values: " + summary);
        Assert.All(s_minimumRates, minimum => Assert.True(score.RateOf(minimum.Key) >= minimum.Value, $"Too few {minimum.Key}: " + summary));
    }
}
