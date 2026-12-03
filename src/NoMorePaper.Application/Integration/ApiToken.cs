namespace NoMorePaper.Application.Integration;

/// <summary>An API token of an account as its owner sees it; never the token itself, which is not stored.</summary>
/// <param name="IncludePrivate">It also sees the deadlines of the account's private documents (F13).</param>
/// <param name="LastUsedAt">Start of the hour of the last use; <c>null</c> when it was never used.</param>
/// <param name="Scope">What it may do (ADR-0029); <see cref="ApiTokenScope.Read"/> for every token from before M6.</param>
public sealed record ApiToken(
    Guid Id, string Name, bool IncludePrivate, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt, ApiTokenScope Scope = ApiTokenScope.Read);
