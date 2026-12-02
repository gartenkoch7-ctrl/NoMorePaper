namespace NoMorePaper.Application.Integration;

/// <summary>The stored token whose hash a request presented.</summary>
/// <param name="LastUsedAt">Start of the hour of the last recorded use; <c>null</c> when it was never used.</param>
public sealed record ApiTokenMatch(ApiTokenIdentity Identity, DateTimeOffset? LastUsedAt);
