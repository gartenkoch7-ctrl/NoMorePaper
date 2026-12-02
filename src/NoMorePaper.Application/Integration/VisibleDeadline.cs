using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Integration;

/// <summary>A deadline whose document a token sees.</summary>
/// <param name="Correspondent">Name of the document's correspondent; <c>null</c> when it has none.</param>
public sealed record VisibleDeadline(Deadline Deadline, string? Correspondent);
