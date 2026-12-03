namespace NoMorePaper.Contracts.Supply;

/// <summary>A meter value entered in the app, by hand or confirmed from a meter photo.</summary>
/// <param name="Value">The meter value in the meter's unit, at least 0, at most three decimal places.</param>
/// <param name="FromPhoto">Read from a meter photo and confirmed by the user; otherwise typed by hand.</param>
/// <param name="DocumentId">The meter photo (a document) the value was read from; only with <paramref name="FromPhoto"/>.</param>
/// <param name="ConfirmedUnusual">The person saw the warning about an odd value and wants it stored anyway.</param>
public sealed record ReadingCreateDto(DateOnly Day, decimal Value, bool FromPhoto, Guid? DocumentId = null, bool ConfirmedUnusual = false);
