namespace NoMorePaper.Contracts.Integration.V1;

/// <summary>The answer to <c>POST /api/v1/readings</c>. Fields are only ever added.</summary>
/// <param name="Outcome">
/// <c>added</c> (first value of the day), <c>replaced</c> (replaced the day's value) or <c>kept</c> (a stronger source,
/// e.g. a value by hand, has the day and stays).
/// </param>
public sealed record ReadingResultV1Dto(string Outcome);
