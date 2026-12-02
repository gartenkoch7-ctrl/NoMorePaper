using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Integration;

/// <summary>
/// The signed-in account creates a read-only token for the integration API (ADR-0028). The token is returned
/// once; only its SHA-256 is stored.
/// </summary>
public sealed class CreateApiToken(
    IApiTokenStore tokens, ICurrentAccount current, IApiTokenGenerator generator, TimeProvider clock, ILogger<CreateApiToken> logger)
{
    /// <param name="name">What it is for, at most <see cref="ApiTokenRules.MaxNameLength"/> characters.</param>
    /// <param name="includePrivate">It also sees the deadlines of the account's private documents (F13).</param>
    public async Task<ApiTokenCreation> CreateAsync(string? name, bool includePrivate, CancellationToken cancellationToken)
    {
        if (ApiTokenRules.CleanName(name) is not { } cleanName)
        {
            logger.ApiKeyRefused(current.Id, "invalid-name");
            return ApiTokenCreation.Refused(ApiTokenOutcome.InvalidName);
        }

        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            logger.AccountGone(current.Id, "create-api-key");
            return ApiTokenCreation.Refused(ApiTokenOutcome.AccountGone);
        }

        var secret = generator.NewToken();
        var now = clock.GetUtcNow();
        var token = new ApiToken(Guid.CreateVersion7(now), cleanName, includePrivate, now, LastUsedAt: null);
        var outcome = await tokens.AddAsync(current.Id, token, ApiTokenSecret.Hash(secret), cancellationToken).ConfigureAwait(false);
        switch (outcome)
        {
            case ApiTokenOutcome.Done:
                logger.ApiKeyCreated(current.Id, token.Id, includePrivate);
                return ApiTokenCreation.Created(token, secret);
            case ApiTokenOutcome.AccountGone:
                logger.AccountGone(current.Id, "create-api-key");
                return ApiTokenCreation.Refused(outcome);
            default:
                logger.ApiKeyRefused(current.Id, "limit");
                return ApiTokenCreation.Refused(ApiTokenOutcome.LimitReached);
        }
    }
}
