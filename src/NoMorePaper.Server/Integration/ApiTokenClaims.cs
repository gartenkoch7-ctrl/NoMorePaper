using System.Globalization;
using System.Security.Claims;
using NoMorePaper.Application.Integration;

namespace NoMorePaper.Server.Integration;

/// <summary>
/// What a request authenticated by an API token carries: the account, the token's row and whether it includes
/// private documents. Claim types of their own, never the cookie's account claim: <c>ICurrentAccount</c> must not
/// take a token for a signed-in account, which would see the account's private documents whatever the switch
/// says. Pure logic.
/// </summary>
internal static class ApiTokenClaims
{
    public const string AccountId = "nmp:api-account";
    public const string KeyId = "nmp:api-key";
    public const string IncludePrivate = "nmp:api-private";
    public const string Scope = "nmp:api-scope";

    public static ClaimsPrincipal CreatePrincipal(ApiTokenIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        Claim[] claims =
        [
            new(AccountId, identity.AccountId.ToString("D", CultureInfo.InvariantCulture)),
            new(KeyId, identity.TokenId.ToString("D", CultureInfo.InvariantCulture)),
            new(IncludePrivate, identity.IncludePrivate ? "true" : "false"),
            new(Scope, identity.Scope.ToString()),
        ];
        return new ClaimsPrincipal(new ClaimsIdentity(claims, ApiTokenRegistration.Scheme));
    }

    /// <returns>The token's identity, or <c>null</c> when the principal was not authenticated by an API token.</returns>
    public static ApiTokenIdentity? Identity(ClaimsPrincipal? principal)
    {
        var identity = principal?.Identities.FirstOrDefault(found =>
            found.IsAuthenticated && string.Equals(found.AuthenticationType, ApiTokenRegistration.Scheme, StringComparison.Ordinal));
        return identity is not null
            && Guid.TryParse(identity.FindFirst(AccountId)?.Value, out var account)
            && Guid.TryParse(identity.FindFirst(KeyId)?.Value, out var key)
                ? new ApiTokenIdentity(key, account, string.Equals(identity.FindFirst(IncludePrivate)?.Value, "true", StringComparison.Ordinal),
                    Enum.TryParse<ApiTokenScope>(identity.FindFirst(Scope)?.Value, out var scope) && Enum.IsDefined(scope) ? scope : ApiTokenScope.Read)
                : null;
    }
}
