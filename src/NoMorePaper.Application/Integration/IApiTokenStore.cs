namespace NoMorePaper.Application.Integration;

/// <summary>
/// The API tokens of the accounts (<c>api_tokens</c>). Only the SHA-256 of a token is stored
/// (<see cref="ApiTokenSecret.Hash"/>); revoking deletes the row, removing an account deletes its tokens.
/// </summary>
public interface IApiTokenStore
{
    /// <summary>The account's tokens, oldest first.</summary>
    Task<IReadOnlyList<ApiToken>> ListAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a token unless the account has <see cref="ApiTokenRules.MaxPerAccount"/> already; the count and the
    /// insert take turns with other additions of the same account.
    /// </summary>
    /// <param name="hash">SHA-256 of the token, <see cref="ApiTokenSecret.HashLength"/> bytes.</param>
    /// <returns><see cref="ApiTokenOutcome.Done"/>, <see cref="ApiTokenOutcome.LimitReached"/> or <see cref="ApiTokenOutcome.AccountGone"/>.</returns>
    Task<ApiTokenOutcome> AddAsync(Guid accountId, ApiToken token, byte[] hash, CancellationToken cancellationToken);

    /// <returns>Whether the account had a token with this id; another account's token is never touched.</returns>
    Task<bool> DeleteAsync(Guid accountId, Guid tokenId, CancellationToken cancellationToken);

    /// <returns>The token with this hash whose account still exists, or <c>null</c>.</returns>
    Task<ApiTokenMatch?> FindAsync(byte[] hash, CancellationToken cancellationToken);

    /// <summary>Records a use at <paramref name="hour"/> unless a use at that hour or later is recorded already.</summary>
    /// <returns>Whether it wrote; <c>false</c> when a parallel request of the same hour was first.</returns>
    Task<bool> RecordUseAsync(Guid tokenId, DateTimeOffset hour, CancellationToken cancellationToken);
}
