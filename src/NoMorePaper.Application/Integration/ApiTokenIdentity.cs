namespace NoMorePaper.Application.Integration;

/// <summary>Who a request of the integration API speaks for: a token of an existing account.</summary>
/// <param name="TokenId">The token's row, never the token itself.</param>
/// <param name="AccountId">The account the token belongs to; the API sees what this account sees.</param>
/// <param name="IncludePrivate">Whether it also sees the account's private documents (F13); otherwise only shared ones.</param>
/// <param name="Scope">What the token may do; the policies of <c>/api/v1</c> check it.</param>
public sealed record ApiTokenIdentity(Guid TokenId, Guid AccountId, bool IncludePrivate, ApiTokenScope Scope = ApiTokenScope.Read);
