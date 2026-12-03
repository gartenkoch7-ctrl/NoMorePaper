using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// The deadlines in the database: what an account sees of them, and the deadline to change. A deadline is
/// visible when its document is (own or not private, not in the trash); every read filters by the viewer, so
/// another account's private document never shows a deadline. Changes are written by
/// <see cref="Classification.IDocumentFieldsStore.SaveAsync"/>, which also holds the document's lock.
/// </summary>
public interface IDeadlineStore
{
    /// <summary>
    /// The open deadlines <paramref name="viewerId"/> sees, with the done ones when <paramref name="includeDone"/>
    /// (never the dismissed), earliest first, optionally only due between <paramref name="from"/> and <paramref name="to"/>.
    /// </summary>
    Task<IReadOnlyList<DeadlineView>> ListVisibleAsync(
        Guid viewerId, DateOnly? from, DateOnly? to, bool includeDone, CancellationToken cancellationToken);

    /// <returns>All deadlines of the document in any state, or <c>null</c> if the viewer may not see the document.</returns>
    Task<IReadOnlyList<DeadlineView>?> ForDocumentAsync(Guid documentId, Guid viewerId, CancellationToken cancellationToken);

    /// <summary>The deadlines of several documents in one query, in any state; documents the viewer may not see contribute none.</summary>
    Task<IReadOnlyList<DeadlineView>> ForDocumentsAsync(IReadOnlyCollection<Guid> documentIds, Guid viewerId, CancellationToken cancellationToken);

    /// <summary>The open deadlines due from <paramref name="today"/> within <paramref name="days"/> (at most <paramref name="max"/>), and the number overdue.</summary>
    Task<UpcomingDeadlines> UpcomingAsync(Guid viewerId, DateOnly today, int days, int max, CancellationToken cancellationToken);

    /// <returns>The deadline as the viewer sees it, or <c>null</c> if it does not exist or the viewer may not see it.</returns>
    Task<DeadlineView?> GetAsync(Guid deadlineId, Guid viewerId, CancellationToken cancellationToken);

    /// <returns>The document of a deadline the viewer sees, or <c>null</c>.</returns>
    Task<Guid?> FindDocumentIdAsync(Guid deadlineId, Guid viewerId, CancellationToken cancellationToken);

    /// <summary>
    /// The deadline, tracked. Call it after the document is locked (<see cref="Classification.IDocumentFieldsStore.FindVisibleAsync"/>),
    /// the order the deadline stage uses, so a change is never replaced by a recognition that runs at the same time.
    /// </summary>
    Task<Deadline?> FindAsync(Guid deadlineId, CancellationToken cancellationToken);

    /// <summary>All deadlines of the document in any state, tracked; call it after the document is locked, like <see cref="FindAsync"/>.</summary>
    Task<IReadOnlyList<Deadline>> FindOfDocumentAsync(Guid documentId, CancellationToken cancellationToken);

    /// <summary>Adds a deadline to the change the document's lock opened.</summary>
    Task AddAsync(Deadline deadline, CancellationToken cancellationToken);

    /// <returns>The kinds the account has changed from the factory setting; the others are missing.</returns>
    Task<IReadOnlyList<DeadlineKindSetting>> GetSettingsAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Stores the settings that differ from the factory setting and drops every other one of the account.</summary>
    /// <returns><c>false</c>, with nothing written, when the account no longer exists.</returns>
    Task<bool> SetSettingsAsync(Guid accountId, IReadOnlyList<DeadlineKindSetting> settings, CancellationToken cancellationToken);
}
