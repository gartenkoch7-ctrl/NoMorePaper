using NoMorePaper.Application.Integration;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Tests.Integration;

/// <summary>What the integration queries return; visibility is the real store's job and is tested on Postgres.</summary>
internal sealed class FakeIntegrationQueries : IIntegrationQueries
{
    public IntegrationDocumentCounts Documents { get; set; } = new(0, 0);

    public List<VisibleDeadline> Open { get; } = [];

    public List<DeadlineKindSetting> Settings { get; } = [];

    /// <summary>The moment <see cref="CountDocumentsAsync"/> was asked about.</summary>
    public DateTimeOffset? NewSince { get; private set; }

    public Task<IntegrationDocumentCounts> CountDocumentsAsync(ApiTokenIdentity who, DateTimeOffset newSince, CancellationToken cancellationToken)
    {
        NewSince = newSince;
        return Task.FromResult(Documents);
    }

    public Task<IReadOnlyList<VisibleDeadline>> OpenDeadlinesAsync(ApiTokenIdentity who, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<VisibleDeadline>>(Open.Where(found => found.Deadline.State == DeadlineState.Open).ToList());

    public Task<IReadOnlyList<DeadlineKindSetting>> KindSettingsAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DeadlineKindSetting>>(Settings);
}
