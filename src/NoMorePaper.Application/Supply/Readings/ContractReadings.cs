namespace NoMorePaper.Application.Supply.Readings;

/// <summary>The meter of a contract and its latest values, newest first.</summary>
public sealed record ContractReadings(ContractMeter Meter, IReadOnlyList<ReadingRow> Recent);
