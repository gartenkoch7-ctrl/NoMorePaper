namespace NoMorePaper.Contracts.Accounts;

/// <summary>An API token of the signed-in account (<c>GET /api/account/api-tokens</c>); never the token itself.</summary>
/// <param name="Name">What it is for, e.g. "Home Assistant".</param>
/// <param name="IncludePrivate">It also sees the deadlines of the account's private documents.</param>
/// <param name="LastUsedAt">Last use, to the hour; <c>null</c> when it was never used.</param>
/// <param name="Scope">What it may do.</param>
public sealed record ApiTokenDto(
    Guid Id, string Name, bool IncludePrivate, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt, ApiTokenScopeDto Scope = ApiTokenScopeDto.Read);
