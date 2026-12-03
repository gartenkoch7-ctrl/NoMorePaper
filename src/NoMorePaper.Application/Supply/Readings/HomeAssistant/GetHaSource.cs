using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>The Home Assistant source of the signed-in account and the sensor of each of its contracts.</summary>
public sealed class GetHaSource(IHaSourceStore store, ICurrentAccount current)
{
    public async Task<HaSourceView> GetAsync(CancellationToken cancellationToken)
    {
        var scope = new ReaderScope(current.Id, IncludePrivate: true);
        var source = await store.GetAsync(current.Id, cancellationToken).ConfigureAwait(false);
        var mappings = await store.ListMappingsAsync(current.Id, scope, cancellationToken).ConfigureAwait(false);
        return new HaSourceView(source?.BaseAddress, source is not null, mappings);
    }
}
