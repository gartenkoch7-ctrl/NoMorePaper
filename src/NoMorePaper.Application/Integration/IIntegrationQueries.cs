using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Integration;

/// <summary>
/// Reads for the integration API. Every query sees what the token's account sees, without documents in the trash,
/// and without the account's private documents unless the token includes them (F13); other accounts' private
/// documents never.
/// </summary>
public interface IIntegrationQueries
{
    /// <summary>Documents to review by the account, and documents received at or after <paramref name="newSince"/>.</summary>
    Task<IntegrationDocumentCounts> CountDocumentsAsync(ApiTokenIdentity who, DateTimeOffset newSince, CancellationToken cancellationToken);

    /// <summary>The open deadlines of the documents the token sees, with the name of each document's correspondent.</summary>
    Task<IReadOnlyList<VisibleDeadline>> OpenDeadlinesAsync(ApiTokenIdentity who, CancellationToken cancellationToken);

    /// <summary>The account's own settings per kind; kinds without one have the factory setting (<see cref="DeadlineDefaults.Complete"/>).</summary>
    Task<IReadOnlyList<DeadlineKindSetting>> KindSettingsAsync(Guid accountId, CancellationToken cancellationToken);
}
