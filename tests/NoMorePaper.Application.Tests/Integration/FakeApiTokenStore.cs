using NoMorePaper.Application.Integration;

namespace NoMorePaper.Application.Tests.Integration;

/// <summary>API tokens in memory, with the rules of the real store (limit, account check, hourly use).</summary>
internal sealed class FakeApiTokenStore : IApiTokenStore
{
    private readonly List<(Guid AccountId, ApiToken Token, byte[] Hash)> _rows = [];

    /// <summary>Accounts that no longer exist; their tokens are not found.</summary>
    public HashSet<Guid> RemovedAccounts { get; } = [];

    /// <summary>Uses written, in order.</summary>
    public List<(Guid TokenId, DateTimeOffset Hour)> RecordedUses { get; } = [];

    public IReadOnlyList<(Guid AccountId, ApiToken Token, byte[] Hash)> Rows => _rows;

    public Task<IReadOnlyList<ApiToken>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ApiToken>>([.. _rows.Where(row => row.AccountId == accountId).Select(row => row.Token)]);

    public Task<ApiTokenOutcome> AddAsync(Guid accountId, ApiToken token, byte[] hash, CancellationToken cancellationToken)
    {
        if (RemovedAccounts.Contains(accountId))
        {
            return Task.FromResult(ApiTokenOutcome.AccountGone);
        }

        if (_rows.Count(row => row.AccountId == accountId) >= ApiTokenRules.MaxPerAccount)
        {
            return Task.FromResult(ApiTokenOutcome.LimitReached);
        }

        _rows.Add((accountId, token, hash));
        return Task.FromResult(ApiTokenOutcome.Done);
    }

    public Task<bool> DeleteAsync(Guid accountId, Guid tokenId, CancellationToken cancellationToken) =>
        Task.FromResult(_rows.RemoveAll(row => row.AccountId == accountId && row.Token.Id == tokenId) > 0);

    public Task<ApiTokenMatch?> FindAsync(byte[] hash, CancellationToken cancellationToken)
    {
        var found = _rows.Where(row => row.Hash.AsSpan().SequenceEqual(hash) && !RemovedAccounts.Contains(row.AccountId)).ToList();
        return Task.FromResult(found.Count == 0
            ? null
            : new ApiTokenMatch(new ApiTokenIdentity(found[0].Token.Id, found[0].AccountId, found[0].Token.IncludePrivate, found[0].Token.Scope), found[0].Token.LastUsedAt));
    }

    public Task<bool> RecordUseAsync(Guid tokenId, DateTimeOffset hour, CancellationToken cancellationToken)
    {
        RecordedUses.Add((tokenId, hour));
        var index = _rows.FindIndex(row => row.Token.Id == tokenId);
        if (index < 0 || (_rows[index].Token.LastUsedAt is { } last && last >= hour))
        {
            return Task.FromResult(false);
        }

        _rows[index] = _rows[index] with { Token = _rows[index].Token with { LastUsedAt = hour } };
        return Task.FromResult(true);
    }
}
