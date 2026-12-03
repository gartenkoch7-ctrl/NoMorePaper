namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>The alert settings per account (table <c>alert_settings</c>). An account without a row has <see cref="AlertSettings.Default"/>.</summary>
public interface IAlertSettingsStore
{
    /// <returns>The account's settings, or the default when it never saved any.</returns>
    Task<AlertSettings> GetAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Replaces the account's settings. Written at once.</summary>
    Task SaveAsync(Guid accountId, AlertSettings settings, DateTimeOffset at, CancellationToken cancellationToken);
}
