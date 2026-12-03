namespace NoMorePaper.Infrastructure.Supply.Readings;

/// <summary>A row of <c>ha_sensor_mappings</c>: the Home Assistant sensor that delivers the meter values of a contract.</summary>
internal sealed class HaMappingRow
{
    /// <summary>One sensor per contract (ADR-0029: one meter per contract).</summary>
    public Guid ContractId { get; set; }

    /// <summary>The account whose Home Assistant source is asked.</summary>
    public Guid AccountId { get; set; }

    public string Sensor { get; set; } = "";

    /// <summary>Name of an <c>HaSensorStatus</c>.</summary>
    public string Status { get; set; } = "";

    public DateTimeOffset? CheckedAt { get; set; }
}
