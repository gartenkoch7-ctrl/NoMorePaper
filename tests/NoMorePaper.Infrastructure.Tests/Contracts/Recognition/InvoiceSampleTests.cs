using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Contracts;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>The invoice samples without a model: the right answers pass the checks, and the excerpts hold every value.</summary>
public sealed class InvoiceSampleTests
{
    public static TheoryData<string> Names => [.. InvoiceSamples.Load().Select(sample => sample.Name)];

    [Fact]
    public void TheCorpus_HasAtLeastEightUtilityDocuments_OfDifferentLayouts()
    {
        var samples = InvoiceSamples.Load();
        var utility = samples.Where(sample => sample.Expected.IsUtilityDocument).ToList();

        Assert.True(utility.Count >= 8);
        Assert.Equal(4, utility.Select(sample => sample.Expected.Commodity).Distinct().Count());
        Assert.Equal(3, utility.Select(sample => sample.Expected.Kind).Distinct().Count());
        Assert.Contains(samples, sample => !sample.Expected.IsUtilityDocument && sample.Hints);
        Assert.Contains(samples, sample => !sample.Hints);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheFilter_LetsThroughWhatTheSampleSays(string name)
    {
        var sample = Sample(name);

        Assert.Equal(sample.Hints, ContractHints.HasHints(sample.Text));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheRightAnswer_PassesTheChecks_OnTheTextAndOnTheExcerpts(string name)
    {
        var sample = Sample(name);

        foreach (var text in new[] { sample.Text, ContractHints.Excerpts(sample.Text) })
        {
            var (reading, rejected) = ContractChecks.Apply(sample.Expected, text);
            Assert.Empty(rejected);
            Assert.Equal(sample.Expected with { MeterValues = reading.MeterValues }, reading);
            Assert.Equal(sample.Expected.MeterValues, reading.MeterValues);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheRightAnswer_GivesANewContract_WithPricesAndMeterValues(string name)
    {
        var sample = Sample(name);
        var context = new ContractContext(sample.Correspondent, Guid.CreateVersion7(), false, null, []);
        var match = ContractMatcher.Match(sample.Expected, context);

        var plan = ContractPlanner.Plan(sample.Expected, context, match, Guid.CreateVersion7(), sample.DocumentDate, DateTimeOffset.UnixEpoch);

        Assert.Equal(sample.Expected.IsUtilityDocument, plan.NewContract is { State: ContractState.Suggested });
        Assert.Equal(sample.Expected is { WorkingPrice: not null, BasePrice: not null, IsUtilityDocument: true }, plan.Tariff is not null);
        Assert.Equal(sample.Expected.MeterValues.Count(value => value.Unit == plan.MeterUnit), plan.MeterValues.Count);
    }

    private static InvoiceSample Sample(string name) => InvoiceSamples.Load().Single(sample => sample.Name == name);
}
