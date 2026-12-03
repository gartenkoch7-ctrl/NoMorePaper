namespace NoMorePaper.Contracts.Supply;

/// <summary>A meter value on a day.</summary>
/// <param name="Value">The meter value in the meter's unit, at most three decimal places.</param>
/// <param name="NeedsReview">Read from a bill, or another source differs much that day ("to be checked").</param>
/// <param name="DocumentId">The bill or photo it was read from; <c>null</c> by hand or from Home Assistant.</param>
public sealed record ReadingDto(Guid Id, DateOnly Day, decimal Value, ReadingSourceDto Source, bool NeedsReview, Guid? DocumentId);
