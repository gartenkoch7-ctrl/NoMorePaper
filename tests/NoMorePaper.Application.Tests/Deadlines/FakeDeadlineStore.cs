using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Tests.Classification;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Tests.Deadlines;

/// <summary>
/// Deadlines in memory. A deadline is visible when its document is in <see cref="Documents"/> and visible to the
/// viewer (privacy rule of <c>Document.IsVisibleTo</c>), as the database store filters.
/// </summary>
internal sealed class FakeDeadlineStore(FakeDocumentFieldsStore documents) : IDeadlineStore
{
    public List<Deadline> Deadlines { get; } = [];

    /// <summary>How often the batch read ran, so a test can tell it replaced one read per document.</summary>
    public int ForDocumentsCalls { get; private set; }

    public Dictionary<Guid, List<DeadlineKindSetting>> Settings { get; } = [];

    public Task<IReadOnlyList<DeadlineView>> ListVisibleAsync(
        Guid viewerId, DateOnly? from, DateOnly? to, bool includeDone, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DeadlineView>>([.. Deadlines
            .Where(deadline => documents.Documents.Exists(document => document.Id == deadline.DocumentId && document.IsVisibleTo(viewerId)))
            .Where(deadline => deadline.State == DeadlineState.Open || (includeDone && deadline.State == DeadlineState.Done))
            .Where(deadline => (from is null || deadline.DueDate >= from) && (to is null || deadline.DueDate <= to))
            .Select(deadline => ViewOf(deadline, viewerId))]);

    public Task<IReadOnlyList<DeadlineView>?> ForDocumentAsync(Guid documentId, Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DeadlineView>?>(
            documents.Documents.Exists(document => document.Id == documentId && document.IsVisibleTo(viewerId))
                ? [.. Deadlines.Where(deadline => deadline.DocumentId == documentId).Select(deadline => ViewOf(deadline, viewerId))]
                : null);

    public Task<IReadOnlyList<DeadlineView>> ForDocumentsAsync(IReadOnlyCollection<Guid> documentIds, Guid viewerId, CancellationToken cancellationToken)
    {
        ForDocumentsCalls++;
        return Task.FromResult<IReadOnlyList<DeadlineView>>([.. Deadlines
            .Where(deadline => documentIds.Contains(deadline.DocumentId)
                && documents.Documents.Exists(document => document.Id == deadline.DocumentId && document.IsVisibleTo(viewerId)))
            .Select(deadline => ViewOf(deadline, viewerId))]);
    }

    public Task<UpcomingDeadlines> UpcomingAsync(Guid viewerId, DateOnly today, int days, int max, CancellationToken cancellationToken) =>
        Task.FromResult(new UpcomingDeadlines(
            Deadlines.Count(deadline => deadline.IsOverdue(today)),
            [.. Deadlines
                .Where(deadline => deadline.State == DeadlineState.Open && deadline.DueDate >= today && deadline.DueDate <= today.AddDays(days))
                .OrderBy(deadline => deadline.DueDate)
                .Take(max)
                .Select(deadline => ViewOf(deadline, viewerId))]));

    public Task<DeadlineView?> GetAsync(Guid deadlineId, Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult(Deadlines.Find(deadline => deadline.Id == deadlineId) is { } found ? ViewOf(found, viewerId) : null);

    public Task<Guid?> FindDocumentIdAsync(Guid deadlineId, Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult(Deadlines.Find(deadline => deadline.Id == deadlineId) is { } found
            && documents.Documents.Exists(document => document.Id == found.DocumentId && document.IsVisibleTo(viewerId))
                ? (Guid?)found.DocumentId
                : null);

    public Task<Deadline?> FindAsync(Guid deadlineId, CancellationToken cancellationToken) =>
        Task.FromResult(Deadlines.Find(deadline => deadline.Id == deadlineId));

    public Task<IReadOnlyList<Deadline>> FindOfDocumentAsync(Guid documentId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Deadline>>([.. Deadlines.Where(deadline => deadline.DocumentId == documentId)]);

    public Task AddAsync(Deadline deadline, CancellationToken cancellationToken)
    {
        Deadlines.Add(deadline);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DeadlineKindSetting>> GetSettingsAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DeadlineKindSetting>>([.. Settings.GetValueOrDefault(accountId) ?? []]);

    /// <summary>Whether the next <see cref="SetSettingsAsync"/> finds the account gone, as if removed meanwhile.</summary>
    public bool AccountRemovedWhileSaving { get; set; }

    public Task<bool> SetSettingsAsync(Guid accountId, IReadOnlyList<DeadlineKindSetting> settings, CancellationToken cancellationToken)
    {
        if (AccountRemovedWhileSaving)
        {
            return Task.FromResult(false);
        }

        Settings[accountId] = [.. settings.Where(setting => setting != DeadlineDefaults.For(setting.Kind))];
        return Task.FromResult(true);
    }

    private DeadlineView ViewOf(Deadline deadline, Guid viewerId)
    {
        var document = documents.Documents.Find(found => found.Id == deadline.DocumentId)!;
        return new DeadlineView(deadline, document.Title, null, document.CanEdit(viewerId), InCalendar: false);
    }
}
