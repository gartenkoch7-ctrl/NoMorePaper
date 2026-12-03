namespace NoMorePaper.Infrastructure.Integration;

/// <summary>
/// A row of <c>api_tokens</c>: a token of an account for the integration API <c>/api/v1</c> (ADR-0007, ADR-0028),
/// read-only unless its <see cref="Scope"/> says otherwise (ADR-0029). Only the SHA-256 of the token is stored;
/// revoking deletes the row.
/// </summary>
internal sealed class ApiTokenRow
{
    /// <summary>Longest name, e.g. "Home Assistant".</summary>
    public const int MaxNameLength = 60;

    /// <summary>Bytes of a SHA-256.</summary>
    public const int HashLength = 32;

    /// <summary>Longest scope name.</summary>
    public const int ScopeLength = 16;

    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string Name { get; set; } = "";

    /// <summary>SHA-256 of the token as the caller sends it; never the token itself.</summary>
    public byte[] Hash { get; set; } = [];

    /// <summary>Whether the token also sees deadlines of the account's private documents (F13; off by default).</summary>
    public bool IncludePrivate { get; set; }

    /// <summary>
    /// Name of its <see cref="Application.Integration.ApiTokenScope"/>: <c>Read</c> (factory default, as every token of M5)
    /// or <c>WriteReadings</c> (M6, ADR-0029: only sends meter readings).
    /// </summary>
    public string Scope { get; set; } = nameof(Application.Integration.ApiTokenScope.Read);

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Written at most once an hour.</summary>
    public DateTimeOffset? LastUsedAt { get; set; }
}
