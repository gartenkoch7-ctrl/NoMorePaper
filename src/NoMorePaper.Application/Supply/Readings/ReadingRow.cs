using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Readings;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>A stored value as the list of measurements shows it.</summary>
/// <param name="ConflictDay">The day of the value it contradicts; set for <see cref="ReadingStatus.Contradiction"/>.</param>
public sealed record ReadingRow(Reading Reading, ReadingStatus Status, DateOnly? ConflictDay);
