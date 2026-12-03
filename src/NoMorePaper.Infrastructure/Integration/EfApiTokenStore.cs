using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Integration;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Integration;

/// <summary>
/// API tokens in Postgres (<c>api_tokens</c>). Tokens go with their account (cascade); a lookup also checks the
/// account still exists, so a removed member's token stops working even before the cascade is visible.
/// </summary>
public sealed class EfApiTokenStore(AppDbContext db) : IApiTokenStore
{
    public async Task<IReadOnlyList<ApiToken>> ListAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var rows = await Tokens()
            .Where(row => row.AccountId == accountId)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(row => new ApiToken(row.Id, row.Name, row.IncludePrivate, row.CreatedAt, row.LastUsedAt, ScopeOf(row.Scope)))];
    }

    public async Task<ApiTokenOutcome> AddAsync(Guid accountId, ApiToken token, byte[] hash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(hash);
        if (hash.Length != ApiTokenRow.HashLength)
        {
            throw new ArgumentException($"A SHA-256 of {ApiTokenRow.HashLength} bytes.", nameof(hash));
        }

        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // The account's row is the lock: two additions at once count one after the other, and the account
            // cannot be removed between the check and the insert.
            var account = await db.Database
                .SqlQuery<int>($"""SELECT 1 AS "Value" FROM users WHERE id = {accountId} FOR NO KEY UPDATE""")
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            if (account.Count == 0)
            {
                return ApiTokenOutcome.AccountGone;
            }

            if (await Tokens().CountAsync(row => row.AccountId == accountId, cancellationToken).ConfigureAwait(false) >= ApiTokenRules.MaxPerAccount)
            {
                return ApiTokenOutcome.LimitReached;
            }

            db.Set<ApiTokenRow>().Add(new ApiTokenRow
            {
                Id = token.Id,
                AccountId = accountId,
                Name = token.Name,
                Hash = hash,
                IncludePrivate = token.IncludePrivate,
                Scope = token.Scope.ToString(),
                CreatedAt = token.CreatedAt.ToUniversalTime(),
                LastUsedAt = token.LastUsedAt?.ToUniversalTime(),
            });
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            db.ChangeTracker.Clear();
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ApiTokenOutcome.Done;
        }
    }

    public async Task<bool> DeleteAsync(Guid accountId, Guid tokenId, CancellationToken cancellationToken) =>
        await db.Set<ApiTokenRow>()
            .Where(row => row.Id == tokenId && row.AccountId == accountId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false) > 0;

    public async Task<ApiTokenMatch?> FindAsync(byte[] hash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hash);
        var row = await Tokens()
            .Where(row => row.Hash == hash && db.Users.Any(user => user.Id == row.AccountId))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return row is null ? null : new ApiTokenMatch(new ApiTokenIdentity(row.Id, row.AccountId, row.IncludePrivate, ScopeOf(row.Scope)), row.LastUsedAt);
    }

    public async Task<bool> RecordUseAsync(Guid tokenId, DateTimeOffset hour, CancellationToken cancellationToken)
    {
        // Conditional, so parallel requests of the same hour write once and an older hour never overwrites a newer one.
        var utc = hour.ToUniversalTime();
        return await db.Set<ApiTokenRow>()
            .Where(row => row.Id == tokenId && (row.LastUsedAt == null || row.LastUsedAt < utc))
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.LastUsedAt, utc), cancellationToken)
            .ConfigureAwait(false) > 0;
    }

    // An unknown name (a newer version wrote it) gets the narrowest right, never a wider one.
    private static ApiTokenScope ScopeOf(string name) =>
        Enum.TryParse<ApiTokenScope>(name, ignoreCase: false, out var scope) && Enum.IsDefined(scope) ? scope : ApiTokenScope.Read;

    private IQueryable<ApiTokenRow> Tokens() => db.Set<ApiTokenRow>().AsNoTracking();
}
