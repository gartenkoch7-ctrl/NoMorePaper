using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Infrastructure.Recognition;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>
/// The measurement of the deadline stage (goal: at least 80 % of the deadlines of the 20 sample documents with the
/// right kind and day, at most 2 wrong ones) against a real Ollama with the model already loaded, only when
/// <c>NOMOREPAPER_TEST_OLLAMA</c> names its address; skipped otherwise, also in CI. Never downloads the model.
/// </summary>
public sealed class DeadlineLiveTests
{
    private const string EndpointVariable = "NOMOREPAPER_TEST_OLLAMA";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheSamples_HaveEightyPercentOfTheirDeadlinesFound_AndAtMostTwoWrong()
    {
        var endpoint = Environment.GetEnvironmentVariable(EndpointVariable);
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint), $"Set {EndpointVariable} to run against a real Ollama.");
        var settings = new OllamaSettings(new Uri(endpoint!.TrimEnd('/') + "/"), OllamaSettings.DefaultModel, OllamaSettings.DefaultTimeout, 4);
        using var assessor = new OllamaDeadlineAssessor(
            new HttpClient { BaseAddress = settings.Endpoint, Timeout = Timeout.InfiniteTimeSpan },
            settings,
            new LlmGate(TimeProvider.System, NullLogger<LlmGate>.Instance),
            TimeProvider.System,
            NullLogger<OllamaDeadlineAssessor>.Instance);

        int expected = 0, right = 0, wrong = 0;
        var durations = new List<double>();
        foreach (var sample in DeadlineSamples.Load())
        {
            var wanted = sample.Deadlines.Select(deadline => (deadline.Kind, deadline.Due)).ToList();
            expected += wanted.Count;
            if (!DeadlineHints.HasHints(sample.Text))
            {
                continue;
            }

            var watch = Stopwatch.StartNew();
            var assessment = await assessor.AssessAsync(
                DeadlineHints.Excerpts(sample.Text, DeadlineHints.MaxExcerptLength), sample.Correspondent, sample.DocumentDate, Ct);
            durations.Add(watch.Elapsed.TotalSeconds);
            var found = DeadlineSamples.Found(sample, assessment);
            right += found.Intersect(wanted).Count();
            wrong += found.Except(wanted).Count();
            TestContext.Current.SendDiagnosticMessage(
                $"{sample.Name}: expected {string.Join(", ", wanted)}, found {string.Join(", ", found)}, model {assessment.Candidates.Count}");
        }

        durations.Sort();
        var summary = string.Create(
            CultureInfo.InvariantCulture,
            $"{right} of {expected} deadlines right ({(double)right / expected:P0}), {wrong} wrong, median {durations[durations.Count / 2]:F1} s per document");
        TestContext.Current.SendDiagnosticMessage(summary);
        Assert.True(right >= 0.8 * expected, "Too few deadlines found: " + summary);
        Assert.True(wrong <= 2, "Too many wrong deadlines: " + summary);
    }
}
