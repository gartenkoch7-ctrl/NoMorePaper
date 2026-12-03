using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>Removes the Home Assistant source of the signed-in account together with its token and sensor assignments.</summary>
public sealed class DisconnectHaSource(IHaSourceStore store, ICurrentAccount current, ILogger<DisconnectHaSource> logger)
{
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        if (await store.DeleteAsync(current.Id, cancellationToken).ConfigureAwait(false))
        {
            logger.HaSourceRemoved(current.Id);
        }
    }
}
