namespace NoMorePaper.Domain.Supply.Readings;

/// <summary>What looks odd about a new meter value (<see cref="ReadingPlausibility.Assess"/>).</summary>
public enum PlausibilityKind
{
    /// <summary>Nothing looks odd.</summary>
    Plausible,

    /// <summary>Lower than the value of an earlier day; a meter only counts up, unless it was replaced.</summary>
    LowerThanEarlier,

    /// <summary>Higher than the value of a later day.</summary>
    HigherThanLater,

    /// <summary>Far more consumed since the last value than the days before suggest.</summary>
    UnusuallyLarge,
}
