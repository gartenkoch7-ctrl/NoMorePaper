namespace NoMorePaper.Application.Supply.Readings;

/// <summary>Whose contracts a reading is stored for: the account, and whether private contracts of it count (ADR-0023).</summary>
/// <param name="IncludePrivate">The account's private contracts are visible; false for an API token that does not include them.</param>
public sealed record ReaderScope(Guid AccountId, bool IncludePrivate);
