namespace NoMorePaper.Infrastructure.Supply.Readings;

/// <summary>A row of <c>ha_sources</c>: an account's Home Assistant as a meter source (ADR-0029). An account without a row has none.</summary>
internal sealed class HaSourceRow
{
    public Guid AccountId { get; set; }

    public string BaseAddress { get; set; } = "";

    /// <summary>The long-lived access token, encrypted with Data Protection; never plain text.</summary>
    public byte[] Token { get; set; } = [];

    public DateTimeOffset UpdatedAt { get; set; }
}
