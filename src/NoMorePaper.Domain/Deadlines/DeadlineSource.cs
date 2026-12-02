namespace NoMorePaper.Domain.Deadlines;

/// <summary>Where a <see cref="Deadline"/> comes from.</summary>
public enum DeadlineSource
{
    /// <summary>Found by the local LLM; "recognized automatically" until somebody confirms or changes it.</summary>
    Recognized,

    /// <summary>Added by hand; counts as confirmed.</summary>
    Manual,
}
