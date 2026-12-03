using NoMorePaper.Application.Contracts.Recognition;

namespace NoMorePaper.Worker.Tests.Contracts.Recognition;

/// <summary>Stands in for the local LLM of the contract stage: answers with <see cref="Behavior"/> and keeps what it was asked.</summary>
internal sealed class FakeContractAssessor : IContractAssessor
{
    /// <summary>What a call does; by default the document is no utility document.</summary>
    public Func<string, ContractReading> Behavior { get; set; } = _ => ContractReading.Nothing;

    public List<(string Excerpts, string? Correspondent, DateOnly DocumentDate)> Requests { get; } = [];

    public static Func<string, ContractReading> Answers(ContractReading reading) => _ => reading;

    public static Func<string, ContractReading> Throws(Exception exception) => _ => throw exception;

    public Task<ContractReading> AssessAsync(string excerpts, string? correspondent, DateOnly documentDate, CancellationToken cancellationToken)
    {
        Requests.Add((excerpts, correspondent, documentDate));
        return Task.FromResult(Behavior(excerpts));
    }
}
