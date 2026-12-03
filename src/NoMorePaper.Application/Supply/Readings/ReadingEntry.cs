using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>A meter value somebody or something wants to store.</summary>
/// <param name="DocumentId">The meter photo for <see cref="ReadingSource.Photo"/>; <c>null</c> for every other source here.</param>
/// <param name="ConfirmedUnusual">The person saw the finding of the plausibility check and wants the value anyway.</param>
public sealed record ReadingEntry(DateOnly Day, decimal Value, ReadingSource Source, Guid? DocumentId = null, bool ConfirmedUnusual = false);
