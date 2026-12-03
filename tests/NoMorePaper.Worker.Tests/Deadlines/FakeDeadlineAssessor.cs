using NoMorePaper.Application.Deadlines;

namespace NoMorePaper.Worker.Tests.Deadlines;

/// <summary>Stands in for the local LLM of the deadline stage: answers with <see cref="Behavior"/> and keeps what it was asked.</summary>
internal sealed class FakeDeadlineAssessor : IDeadlineAssessor
{
    /// <summary>What a call does; by default the LLM finds no deadline.</summary>
    public Func<string, DeadlineAssessment> Behavior { get; set; } = _ => new DeadlineAssessment([]);

    public List<(string Excerpts, string? Correspondent, DateOnly DocumentDate)> Requests { get; } = [];

    public static Func<string, DeadlineAssessment> Answers(params DeadlineCandidate[] candidates) => _ => new DeadlineAssessment(candidates);

    public static Func<string, DeadlineAssessment> Throws(Exception exception) => _ => throw exception;

    public Task<DeadlineAssessment> AssessAsync(string excerpts, string? correspondent, DateOnly documentDate, CancellationToken cancellationToken)
    {
        Requests.Add((excerpts, correspondent, documentDate));
        return Task.FromResult(Behavior(excerpts));
    }
}
