using NoMorePaper.Application.Accounts;
using NoMorePaper.Domain.Supply.Readings;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>The meter of a contract and its latest values for the signed-in account (the measurement page).</summary>
public sealed class GetContractReadings(IReadingStore store, ICurrentAccount current)
{
    /// <summary>How many values the list shows.</summary>
    public const int RecentCount = 10;

    /// <returns>The meter and values, or <c>null</c> when the contract or its meter does not exist or is not visible.</returns>
    public async Task<ContractReadings?> GetAsync(Guid contractId, CancellationToken cancellationToken)
    {
        if (await store.FindByContractAsync(contractId, new ReaderScope(current.Id, IncludePrivate: true), cancellationToken).ConfigureAwait(false) is not { } meter)
        {
            return null;
        }

        var all = await store.ListAsync(meter.Meter.Id, cancellationToken).ConfigureAwait(false);
        var recent = all
            .OrderByDescending(reading => reading.Day)
            .Take(RecentCount)
            .Select(reading =>
            {
                var status = ReadingStatusRule.Of(reading, all, out var conflictDay);
                return new ReadingRow(reading, status, conflictDay);
            })
            .ToList();
        return new ContractReadings(meter, recent);
    }
}
