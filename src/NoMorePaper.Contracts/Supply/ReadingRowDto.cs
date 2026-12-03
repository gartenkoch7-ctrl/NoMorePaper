namespace NoMorePaper.Contracts.Supply;

/// <summary>A stored value in the list of measurements.</summary>
/// <param name="ConflictDay">The day of the value it contradicts; set for <see cref="ReadingStatusDto.Contradiction"/>.</param>
public sealed record ReadingRowDto(ReadingDto Reading, ReadingStatusDto Status, DateOnly? ConflictDay);
