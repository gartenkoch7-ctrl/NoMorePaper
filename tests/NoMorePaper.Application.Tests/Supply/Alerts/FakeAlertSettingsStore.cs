using NoMorePaper.Application.Supply.Alerts;

namespace NoMorePaper.Application.Tests.Supply.Alerts;

/// <summary>Alert settings in memory, per account.</summary>
internal sealed class FakeAlertSettingsStore : IAlertSettingsStore
{
    private readonly Dictionary<Guid, AlertSettings> _byAccount = [];

    public int Saves { get; private set; }

    public Task<AlertSettings> GetAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult(_byAccount.GetValueOrDefault(accountId, AlertSettings.Default));

    public Task SaveAsync(Guid accountId, AlertSettings settings, DateTimeOffset at, CancellationToken cancellationToken)
    {
        _byAccount[accountId] = settings;
        Saves++;
        return Task.CompletedTask;
    }
}
