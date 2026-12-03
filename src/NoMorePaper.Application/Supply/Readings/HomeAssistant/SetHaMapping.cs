using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>Assigns a Home Assistant sensor to the meter of a contract, or removes it (a blank sensor).</summary>
public sealed class SetHaMapping(IHaSourceStore store, ICurrentAccount current, ILogger<SetHaMapping> logger)
{
    public async Task<HaMappingOutcome> SetAsync(Guid contractId, string? sensor, CancellationToken cancellationToken)
    {
        var remove = string.IsNullOrWhiteSpace(sensor);
        var clean = remove ? null : HaRules.CleanSensor(sensor);
        if (!remove && clean is null)
        {
            return Refused(contractId, HaMappingOutcome.InvalidSensor);
        }

        if (await store.GetAsync(current.Id, cancellationToken).ConfigureAwait(false) is null)
        {
            return Refused(contractId, HaMappingOutcome.NoSource);
        }

        var scope = new ReaderScope(current.Id, IncludePrivate: true);
        if (!await store.SetMappingAsync(current.Id, contractId, clean, scope, cancellationToken).ConfigureAwait(false))
        {
            return Refused(contractId, HaMappingOutcome.NotFound);
        }

        logger.HaMappingSet(contractId, assigned: clean is not null);
        return HaMappingOutcome.Saved;
    }

    private HaMappingOutcome Refused(Guid contractId, HaMappingOutcome outcome)
    {
        logger.HaMappingRefused(contractId, outcome);
        return outcome;
    }
}
