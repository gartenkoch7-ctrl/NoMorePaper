namespace NoMorePaper.Contracts.Cancellation;

/// <summary>The letter as text, and the mandatory values that are still missing; with any missing, no PDF can be made.</summary>
/// <param name="Text">The whole letter, line breaks as <c>\n</c>.</param>
/// <param name="Missing">Mandatory values that are empty, in the order of the form.</param>
public sealed record CancellationPreviewDto(string Text, IReadOnlyList<LetterFieldDto> Missing);
