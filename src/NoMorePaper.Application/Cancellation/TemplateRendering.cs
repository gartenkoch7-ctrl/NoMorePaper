namespace NoMorePaper.Application.Cancellation;

/// <summary>A template with its values put in.</summary>
/// <param name="Text">The text; a mandatory key without a value is empty in it, so use it only when <see cref="Missing"/> is empty.</param>
/// <param name="Missing">Mandatory keys without a value, in order of first appearance.</param>
public sealed record TemplateRendering(string Text, IReadOnlyList<string> Missing);
