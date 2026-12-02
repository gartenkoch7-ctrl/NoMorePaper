using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>The signed-in account sets how each deadline kind is handled (adoption and lead time).</summary>
public sealed class ChangeDeadlineSettings(IDeadlineStore deadlines, ICurrentAccount current, ILogger<ChangeDeadlineSettings> logger)
{
    private const string Action = "change-settings";

    /// <param name="settings">Exactly one setting per kind, already checked by <see cref="DeadlineKindSetting"/>.</param>
    public async Task<ChangeOutcome> ChangeAsync(IReadOnlyList<DeadlineKindSetting> settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            logger.AccountGone(current.Id, Action);
            return ChangeOutcome.AccountGone;
        }

        // A list that misses a kind or has one twice is a client mistake, not something to guess around.
        var kinds = Enum.GetValues<DeadlineKind>();
        if (settings.Count != kinds.Length || kinds.Any(kind => settings.Count(setting => setting.Kind == kind) != 1))
        {
            logger.DeadlineSettingsRefused(current.Id, ChangeOutcome.Invalid);
            return ChangeOutcome.Invalid;
        }

        if (!await deadlines.SetSettingsAsync(current.Id, settings, cancellationToken).ConfigureAwait(false))
        {
            logger.AccountGone(current.Id, Action);
            return ChangeOutcome.AccountGone;
        }

        logger.DeadlineSettingsChanged(current.Id, settings.Count);
        return ChangeOutcome.Changed;
    }
}
