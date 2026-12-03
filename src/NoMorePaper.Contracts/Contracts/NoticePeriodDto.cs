namespace NoMorePaper.Contracts.Contracts;

/// <summary>Notice period, e.g. 3 months or 6 weeks before the end of a term.</summary>
/// <param name="Value">At least 0; at most 366 days, 52 weeks or 24 months.</param>
public sealed record NoticePeriodDto(int Value, NoticeUnitDto Unit);
