namespace NoMorePaper.Domain.Supply;

/// <summary>
/// Where a <see cref="Reading"/> comes from (ADR-0029). Every reading keeps its source. For the same day the order
/// is Manual › Invoice › Photo › HomeAssistant (<see cref="ReadingPriority"/>). Stored by name, so members may be
/// added but never renamed; the order of the members is not the priority.
/// </summary>
public enum ReadingSource
{
    /// <summary>Entered by hand; counts as confirmed.</summary>
    Manual,

    /// <summary>Read from a bill by OCR and the local LLM; counts at once but needs review.</summary>
    Invoice,

    /// <summary>Read from a photo of the meter and confirmed by the user before it was stored.</summary>
    Photo,

    /// <summary>The last value of the day from Home Assistant (sent by it or fetched from it).</summary>
    HomeAssistant,
}
