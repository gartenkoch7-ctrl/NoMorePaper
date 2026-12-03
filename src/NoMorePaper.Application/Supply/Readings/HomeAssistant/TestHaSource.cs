using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Security;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>
/// "Test the connection": lists the sensors Home Assistant offers and checks each assigned sensor, without storing a
/// value. The statuses are kept, so the settings show them after a reload.
/// </summary>
public sealed class TestHaSource(
    IHaSourceStore store, IHaClient client, HaSourceSecrets secrets, ICurrentAccount current, TimeProvider clock, ILogger<TestHaSource> logger)
{
    /// <returns>The result, or <c>null</c> when no source is set up.</returns>
    public async Task<HaTestResult?> TestAsync(CancellationToken cancellationToken)
    {
        if (await store.GetAsync(current.Id, cancellationToken).ConfigureAwait(false) is not { } source)
        {
            return null;
        }

        var empty = new Dictionary<Guid, HaSensorStatus>();
        string token;
        try
        {
            token = secrets.Read(source.ProtectedToken);
        }
        catch (SecretUnreadableException)
        {
            logger.HaTokenUnreadable(current.Id);
            return new HaTestResult(HaSensorStatus.TokenUnreadable, [], empty);
        }

        var address = new Uri(source.BaseAddress, UriKind.Absolute);
        var probe = await client.ListSensorsAsync(address, token, cancellationToken).ConfigureAwait(false);
        var statuses = new Dictionary<Guid, HaSensorStatus>();
        var scope = new ReaderScope(current.Id, IncludePrivate: true);
        foreach (var mapping in await store.ListMappingsAsync(current.Id, scope, cancellationToken).ConfigureAwait(false))
        {
            if (mapping.Sensor is null)
            {
                continue;
            }

            // Without a connection every sensor fails the same way; no use asking one by one.
            var status = probe.Status != HaSensorStatus.Connected
                ? probe.Status
                : (await client.ReadAsync(address, token, mapping.Sensor, cancellationToken).ConfigureAwait(false)).Status;
            statuses[mapping.ContractId] = status;
            await store.RecordStatusAsync(mapping.ContractId, status, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }

        logger.HaTested(current.Id, probe.Status, statuses.Count);
        return new HaTestResult(probe.Status, probe.Sensors, statuses);
    }
}
