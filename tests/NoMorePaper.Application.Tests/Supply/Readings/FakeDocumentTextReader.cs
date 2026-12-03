using NoMorePaper.Application.Documents;

namespace NoMorePaper.Application.Tests.Supply.Readings;

/// <summary>The recognised text of documents by id; a document that is not in it does not exist or is private to another.</summary>
internal sealed class FakeDocumentTextReader : IDocumentTextReader
{
    public Dictionary<Guid, string?> Texts { get; } = [];

    public Task<DocumentText?> GetAsync(Guid id, Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult(Texts.TryGetValue(id, out var text) ? new DocumentText(text) : null);
}
