namespace NoMorePaper.Contracts.Supply;

/// <summary>Sets up or changes the source (<c>PUT /api/readings/home-assistant</c>).</summary>
/// <param name="Address">http or https address of Home Assistant, e.g. <c>http://homeassistant.local:8123</c>.</param>
/// <param name="AccessToken">A long-lived access token made in Home Assistant; <c>null</c> or empty keeps the stored one.</param>
public sealed record HaSourceSaveDto(string Address, string? AccessToken)
{
    // The generated ToString would print the token; nothing may carry it into a log by accident.
    public override string ToString() => nameof(HaSourceSaveDto);
}
