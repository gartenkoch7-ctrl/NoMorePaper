using NoMorePaper.Application.Accounts;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>The signed-in account's setting for each deadline kind.</summary>
public sealed class GetDeadlineSettings(IDeadlineStore deadlines, ICurrentAccount current)
{
    /// <returns>One setting per kind, in the order of <see cref="DeadlineKind"/>: the account's own, else the factory setting.</returns>
    public async Task<IReadOnlyList<DeadlineKindSetting>> GetAsync(CancellationToken cancellationToken) =>
        DeadlineDefaults.Complete(await deadlines.GetSettingsAsync(current.Id, cancellationToken).ConfigureAwait(false));
}
