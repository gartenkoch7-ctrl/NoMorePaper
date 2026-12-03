namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>How saving the Home Assistant source ended.</summary>
public enum HaSaveOutcome
{
    Saved,

    /// <summary>Not an http or https address of a host.</summary>
    InvalidAddress,

    /// <summary>The access token is empty, too long or has blanks inside.</summary>
    InvalidToken,

    /// <summary>A new source needs an access token.</summary>
    TokenRequired,

    AccountGone,
}
