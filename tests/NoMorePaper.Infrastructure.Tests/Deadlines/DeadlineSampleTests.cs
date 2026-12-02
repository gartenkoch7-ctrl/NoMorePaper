using NoMorePaper.Application.Deadlines;
using NoMorePaper.Infrastructure.Recognition;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>The 20 sample documents without a model: the pre-filter, and the checks on the right answers.</summary>
public sealed class DeadlineSampleTests
{
    [Fact]
    public void TheSamples_AreTwentyDocuments_WithSixteenDeadlines()
    {
        var samples = DeadlineSamples.Load();

        Assert.Equal(20, samples.Count);
        Assert.Equal(16, samples.Sum(sample => sample.Deadlines.Count));
    }

    [Fact]
    public void ThePreFilter_LetsEveryDocumentWithADeadlineThrough_AndStopsThoseWithoutASignal()
    {
        foreach (var sample in DeadlineSamples.Load())
        {
            Assert.True(sample.Hints == DeadlineHints.HasHints(sample.Text), sample.Name);
            Assert.True(sample.Hints || sample.Deadlines.Count == 0, sample.Name);
        }
    }

    [Fact]
    public void TheExcerpts_KeepEveryDayTheRightAnswerCopies()
    {
        foreach (var sample in DeadlineSamples.Load().Where(sample => sample.Hints))
        {
            var excerpts = DeadlineHints.Excerpts(sample.Text, DeadlineHints.MaxExcerptLength);
            var assessment = DeadlineAnswer.Parse($"{{\"deadlines\":[{string.Join(',', sample.Deadlines.Select(deadline => deadline.Answer))}]}}");

            Assert.True(assessment.Candidates.Count == DeadlineSamples.Found(sample with { Text = excerpts }, assessment).Count, sample.Name);
        }
    }

    [Fact]
    public void TheChecks_KeepTheRightAnswers_AsTheirDays()
    {
        foreach (var sample in DeadlineSamples.Load())
        {
            var assessment = DeadlineAnswer.Parse($"{{\"deadlines\":[{string.Join(',', sample.Deadlines.Select(deadline => deadline.Answer))}]}}");

            Assert.Equal(sample.Deadlines.Select(deadline => (deadline.Kind, deadline.Due)), DeadlineSamples.Found(sample, assessment));
        }
    }
}
