namespace NoMorePaper.Contracts.Accounts;

/// <summary>Makes a read-only token for the integration API (<c>POST /api/account/api-tokens</c>).</summary>
/// <param name="Name">What it is for, at most 60 characters.</param>
/// <param name="IncludePrivate">It also sees the deadlines of the account's private documents (off by default, F13).</param>
/// <param name="Scope">What it may do; a token that writes readings reads nothing, so it never includes private deadlines.</param>
public sealed record ApiTokenCreateDto(string Name, bool IncludePrivate, ApiTokenScopeDto Scope = ApiTokenScopeDto.Read);
