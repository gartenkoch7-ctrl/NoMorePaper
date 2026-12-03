using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Integration;

/// <summary>
/// Finds the account a presented API token speaks for (ADR-0028): by its SHA-256, only while the account exists.
/// The last use is recorded to the hour, at most once an hour, so polling does not write on every request.
/// </summary>
public sealed class ResolveApiToken(IApiTokenStore tokens, TimeProvider clock, ILogger<ResolveApiToken> logger)
{
    /// <returns>Who the token speaks for, or <c>null</c> when it is malformed, unknown, revoked or its account was removed.</returns>
    public async Task<ApiTokenIdentity?> ResolveAsync(string? token, CancellationToken cancellationToken)
    {
        if (!ApiTokenSecret.IsWellFormed(token))
        {
            return null;
        }

        if (await tokens.FindAsync(ApiTokenSecret.Hash(token!), cancellationToken).ConfigureAwait(false) is not { } match)
        {
            return null;
        }

        var hour = ApiTokenRules.LastUseOf(clock.GetUtcNow());
        if ((match.LastUsedAt is not { } last || last < hour)
            && await tokens.RecordUseAsync(match.Identity.TokenId, hour, cancellationToken).ConfigureAwait(false))
        {
            logger.ApiKeyUseRecorded(match.Identity.TokenId, match.Identity.AccountId, hour);
        }

        return match.Identity;
    }
}
