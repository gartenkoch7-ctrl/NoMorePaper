namespace NoMorePaper.Domain.Supply.Readings;

/// <summary>The result of <see cref="ReadingPlausibility.Assess"/>.</summary>
/// <param name="ReferenceDay">The day of the value the finding compares with; <c>null</c> when plausible.</param>
/// <param name="ReferenceValue">That value; <c>null</c> when plausible.</param>
public sealed record PlausibilityFinding(PlausibilityKind Kind, DateOnly? ReferenceDay, decimal? ReferenceValue)
{
    /// <summary>Nothing looks odd.</summary>
    public static PlausibilityFinding Plausible { get; } = new(PlausibilityKind.Plausible, null, null);

    public bool IsPlausible => Kind == PlausibilityKind.Plausible;
}
