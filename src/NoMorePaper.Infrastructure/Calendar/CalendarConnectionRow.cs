namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// A row of <c>calendar_connections</c>: an account's iCloud calendar (ADR-0012). An account without a row is
/// not connected.
/// </summary>
internal sealed class CalendarConnectionRow
{
    public Guid AccountId { get; set; }

    /// <summary>Address of the calendar "NoMorePaper" found or created when connecting.</summary>
    public string CalendarUrl { get; set; } = "";

    /// <summary>
    /// Name of a status of <c>CalendarStatusDto</c> except <c>NotConnected</c>: <c>Ok</c>, <c>AuthFailed</c>,
    /// <c>Throttled</c> or <c>Failing</c>.
    /// </summary>
    public string Status { get; set; } = "";

    /// <summary>Technical class of the last failure (no content), e.g. <c>auth</c> or <c>network</c>; <c>null</c> after a good sync.</summary>
    public string? Problem { get; set; }

    public DateTimeOffset? LastSyncAt { get; set; }

    /// <summary>The last daily sync that compared every event with the calendar (ETags).</summary>
    public DateTimeOffset? LastFullSyncAt { get; set; }

    /// <summary>Apple ID and app-specific password, encrypted together with Data Protection; never plain text.</summary>
    public byte[] Secret { get; set; } = [];

    public DateTimeOffset UpdatedAt { get; set; }
}
