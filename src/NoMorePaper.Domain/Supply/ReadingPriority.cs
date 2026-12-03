namespace NoMorePaper.Domain.Supply;

/// <summary>Which source wins for the same day and meter (ADR-0029): Manual › Invoice › Photo › HomeAssistant.</summary>
public static class ReadingPriority
{
    /// <summary>0 is the strongest source.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The source is unknown.</exception>
    public static int Rank(ReadingSource source) => source switch
    {
        ReadingSource.Manual => 0,
        ReadingSource.Invoice => 1,
        ReadingSource.Photo => 2,
        ReadingSource.HomeAssistant => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown source."),
    };

    /// <summary>Whether a value from <paramref name="incoming"/> replaces one from <paramref name="existing"/>: same or stronger source.</summary>
    public static bool Replaces(ReadingSource incoming, ReadingSource existing) => Rank(incoming) <= Rank(existing);
}
