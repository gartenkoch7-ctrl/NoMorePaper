using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Security;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>
/// Fetches the meter values from Home Assistant (ADR-0029, way 2): for every account with a source, the current value
/// of each assigned sensor is stored as the day's value from <see cref="ReadingSource.HomeAssistant"/>. A second fetch
/// on the same day replaces the first, so the day keeps the last one. A failing sensor never stops the others.
/// </summary>
public sealed class PollHaReadings(
    IHaSourceStore store, IHaClient client, HaSourceSecrets secrets, RecordReading record, TimeProvider clock, ILogger<PollHaReadings> logger)
{
    /// <summary>One run over all accounts.</summary>
    /// <param name="day">The household's local day the values belong to.</param>
    /// <returns>Values stored and sensors that failed.</returns>
    public async Task<(int Recorded, int Failed)> RunAsync(DateOnly day, CancellationToken cancellationToken)
    {
        int recorded = 0, failed = 0;
        foreach (var accountId in await store.ListAccountsAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                var (done, bad) = await PollAccountAsync(accountId, day, cancellationToken).ConfigureAwait(false);
                recorded += done;
                failed += bad;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One account that cannot be fetched (bad address, database error) must not stop the others.
                logger.HaAccountFailed(accountId, exception.GetType().Name);
                failed++;
            }
        }

        logger.HaPollFinished(recorded, failed);
        return (recorded, failed);
    }

    private async Task<(int Recorded, int Failed)> PollAccountAsync(Guid accountId, DateOnly day, CancellationToken cancellationToken)
    {
        if (await store.GetAsync(accountId, cancellationToken).ConfigureAwait(false) is not { } source)
        {
            return (0, 0);
        }

        var scope = new ReaderScope(accountId, IncludePrivate: true);
        var mappings = (await store.ListMappingsAsync(accountId, scope, cancellationToken).ConfigureAwait(false))
            .Where(mapping => mapping.Sensor is not null)
            .ToList();
        string token;
        try
        {
            token = secrets.Read(source.ProtectedToken);
        }
        catch (SecretUnreadableException)
        {
            logger.HaTokenUnreadable(accountId);
            foreach (var mapping in mappings)
            {
                await store.RecordStatusAsync(mapping.ContractId, HaSensorStatus.TokenUnreadable, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            }

            return (0, mappings.Count);
        }

        var address = new Uri(source.BaseAddress, UriKind.Absolute);
        int recorded = 0, failed = 0;
        foreach (var mapping in mappings)
        {
            var status = await PollSafelyAsync(address, token, mapping, scope, day, cancellationToken).ConfigureAwait(false);
            await store.RecordStatusAsync(mapping.ContractId, status, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            if (status == HaSensorStatus.Connected)
            {
                recorded++;
            }
            else
            {
                failed++;
                logger.HaSensorFailed(mapping.ContractId, status);
            }
        }

        return (recorded, failed);
    }

    private async Task<HaSensorStatus> PollSafelyAsync(
        Uri address, string token, HaMapping mapping, ReaderScope scope, DateOnly day, CancellationToken cancellationToken)
    {
        try
        {
            return await PollOneAsync(address, token, mapping, scope, day, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The status is logged with the contract by the caller (6227).
            return HaSensorStatus.Unreachable;
        }
    }

    private async Task<HaSensorStatus> PollOneAsync(
        Uri address, string token, HaMapping mapping, ReaderScope scope, DateOnly day, CancellationToken cancellationToken)
    {
        var read = await client.ReadAsync(address, token, mapping.Sensor!, cancellationToken).ConfigureAwait(false);
        if (read.Status != HaSensorStatus.Connected || read.Value is not { } raw)
        {
            return read.Status == HaSensorStatus.Connected ? HaSensorStatus.NotANumber : read.Status;
        }

        if (HaUnitConversion.ToMeterUnit(raw, read.Unit, mapping.Unit) is not { } value)
        {
            return HaSensorStatus.NotANumber;
        }

        var result = await record.ForMeterAsync(
            mapping.MeterId, scope, new ReadingEntry(day, value, ReadingSource.HomeAssistant), cancellationToken).ConfigureAwait(false);

        // A value the plausibility rules refuse (negative, too large) is no number a meter can have.
        return result.Outcome is RecordOutcome.Added or RecordOutcome.Replaced or RecordOutcome.Kept ? HaSensorStatus.Connected : HaSensorStatus.NotANumber;
    }
}
