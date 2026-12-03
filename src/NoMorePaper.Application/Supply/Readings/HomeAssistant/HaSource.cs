namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>An account's Home Assistant as a meter source (<c>ha_sources</c>).</summary>
/// <param name="BaseAddress">Address of Home Assistant, without a trailing slash.</param>
/// <param name="ProtectedToken">The access token, encrypted (<see cref="HaSourceSecrets"/>).</param>
public sealed record HaSource(Guid AccountId, string BaseAddress, byte[] ProtectedToken)
{
    // The encrypted token is not printed either.
    public override string ToString() => nameof(HaSource);
}
