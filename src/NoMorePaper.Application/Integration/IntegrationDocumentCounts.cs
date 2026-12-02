namespace NoMorePaper.Application.Integration;

/// <summary>Document numbers of the integration summary, as a token sees them.</summary>
/// <param name="ToReview">Documents whose fields wait for the account's review (the rule of "to review").</param>
/// <param name="NewDocuments">Documents received since the given moment.</param>
public sealed record IntegrationDocumentCounts(int ToReview, int NewDocuments);
