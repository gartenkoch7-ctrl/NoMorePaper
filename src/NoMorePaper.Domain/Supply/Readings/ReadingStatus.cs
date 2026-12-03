namespace NoMorePaper.Domain.Supply.Readings;

/// <summary>How a stored value is shown in the list of measurements; always as a symbol and a word.</summary>
public enum ReadingStatus
{
    /// <summary>Entered or confirmed by a person, and nothing contradicts it.</summary>
    Checked,

    /// <summary>"To be checked": read from a bill, or another source differed much that day.</summary>
    ToCheck,

    /// <summary>"Contradiction": needs review and the meter's other values cannot all be true (a lower value on a later day).</summary>
    Contradiction,
}
