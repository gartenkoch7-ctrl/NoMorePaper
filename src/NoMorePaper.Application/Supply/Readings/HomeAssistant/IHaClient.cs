namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>
/// Talks to the household's own Home Assistant (REST API, long-lived access token). Never leaves the home network
/// (ADR-0002) and never follows a redirect, so the token reaches only the address the person entered.
/// </summary>
public interface IHaClient
{
    Task<HaProbe> ListSensorsAsync(Uri baseAddress, string accessToken, CancellationToken cancellationToken);

    Task<HaSensorValue> ReadAsync(Uri baseAddress, string accessToken, string sensor, CancellationToken cancellationToken);
}
