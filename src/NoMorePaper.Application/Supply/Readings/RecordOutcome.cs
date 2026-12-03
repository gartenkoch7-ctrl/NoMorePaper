namespace NoMorePaper.Application.Supply.Readings;

/// <summary>How storing a meter value ended (<see cref="RecordReading"/>).</summary>
public enum RecordOutcome
{
    /// <summary>Stored as the first value of its day.</summary>
    Added,

    /// <summary>Replaced the value of the same day: the same or a stronger source.</summary>
    Replaced,

    /// <summary>The value of the same day is from a stronger source and stays; a big difference marks it "to be checked".</summary>
    Kept,

    /// <summary>The value looks odd and the person has not confirmed it yet; nothing was stored.</summary>
    NeedsConfirmation,

    /// <summary>The contract or meter does not exist or is not visible.</summary>
    MeterNotFound,

    /// <summary>The value is negative, too large or has more than three decimal places.</summary>
    InvalidValue,

    /// <summary>The day lies in the future, or before the year 2000.</summary>
    InvalidDay,

    /// <summary>The photo of a value read from a photo does not exist or is not visible.</summary>
    DocumentNotFound,
}
