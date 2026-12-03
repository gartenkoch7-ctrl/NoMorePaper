namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>An account's Home Assistant (<c>ha_sources</c>) and the sensor of each contract (<c>ha_sensor_mappings</c>).</summary>
public interface IHaSourceStore
{
    Task<HaSource?> GetAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Creates or changes the source; a <c>null</c> token keeps the stored one.</summary>
    /// <returns><c>false</c> when there is no stored token to keep (a new source needs one), or the account is gone.</returns>
    Task<bool> SaveAsync(Guid accountId, string baseAddress, byte[]? protectedToken, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>Removes the source and the account's sensor assignments.</summary>
    /// <returns>Whether there was a source.</returns>
    Task<bool> DeleteAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>The contracts with a meter that the account sees, each with its sensor; the account's own assignments only.</summary>
    Task<IReadOnlyList<HaMapping>> ListMappingsAsync(Guid accountId, ReaderScope who, CancellationToken cancellationToken);

    /// <summary>Assigns a sensor to the meter of a contract, or removes the assignment with <c>null</c>.</summary>
    /// <returns><c>false</c> when the contract or its meter does not exist or is not visible.</returns>
    Task<bool> SetMappingAsync(Guid accountId, Guid contractId, string? sensor, ReaderScope who, CancellationToken cancellationToken);

    Task RecordStatusAsync(Guid contractId, HaSensorStatus status, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>The accounts that have a Home Assistant source.</summary>
    Task<IReadOnlyList<Guid>> ListAccountsAsync(CancellationToken cancellationToken);
}
