namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>How assigning a sensor to a contract ended.</summary>
public enum HaMappingOutcome
{
    Saved,

    /// <summary>Not an entity id of a sensor.</summary>
    InvalidSensor,

    /// <summary>The contract or its meter does not exist or is not visible.</summary>
    NotFound,

    /// <summary>There is no Home Assistant source to assign a sensor of.</summary>
    NoSource,
}
