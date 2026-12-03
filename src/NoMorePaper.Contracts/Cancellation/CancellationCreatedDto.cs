namespace NoMorePaper.Contracts.Cancellation;

/// <summary>The letter was made as PDF and put on the contract.</summary>
/// <param name="DocumentId">The document (open it in the viewer).</param>
public sealed record CancellationCreatedDto(Guid DocumentId);
