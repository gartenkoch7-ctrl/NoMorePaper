namespace NoMorePaper.Contracts.Supply;

/// <summary>The proposal from a meter photo (<c>GET /api/readings/contracts/{id}/photo-proposal?documentId=</c>); never a stored value.</summary>
/// <param name="Value">The candidate; set when <paramref name="Status"/> is <see cref="MeterPhotoStatusDto.Found"/>.</param>
public sealed record MeterPhotoProposalDto(MeterPhotoStatusDto Status, decimal? Value);
