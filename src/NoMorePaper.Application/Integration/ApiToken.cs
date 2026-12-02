namespace NoMorePaper.Application.Integration;

/// <summary>An API token of an account as its owner sees it; never the token itself, which is not stored.</summary>
/// <param name="IncludePrivate">It also sees the deadlines of the account's private documents (F13).</param>
/// <param name="LastUsedAt">Start of the hour of the last use; <c>null</c> when it was never used.</param>
public sealed record ApiToken(Guid Id, string Name, bool IncludePrivate, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);
