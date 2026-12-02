using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Integration;

/// <summary>The signed-in account revokes one of its API tokens; the next request with it is refused at once.</summary>
public sealed class RevokeApiToken(IApiTokenStore tokens, ICurrentAccount current, ILogger<RevokeApiToken> logger)
{
    /// <returns><see cref="ApiTokenOutcome.Done"/>, <see cref="ApiTokenOutcome.NotFound"/> or <see cref="ApiTokenOutcome.AccountGone"/>.</returns>
    public async Task<ApiTokenOutcome> RevokeAsync(Guid tokenId, CancellationToken cancellationToken)
    {
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            logger.AccountGone(current.Id, "revoke-api-key");
            return ApiTokenOutcome.AccountGone;
        }

        if (!await tokens.DeleteAsync(current.Id, tokenId, cancellationToken).ConfigureAwait(false))
        {
            logger.ApiKeyNotFound(current.Id, tokenId);
            return ApiTokenOutcome.NotFound;
        }

        logger.ApiKeyRevoked(current.Id, tokenId);
        return ApiTokenOutcome.Done;
    }
}
