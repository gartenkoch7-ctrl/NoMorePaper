namespace NoMorePaper.Application.Supply.Readings;

/// <summary>The proposal from a meter photo (<see cref="ProposeReadingFromPhoto"/>); never a stored value.</summary>
/// <param name="Value">The candidate; set when <paramref name="Status"/> is <see cref="PhotoProposalStatus.Found"/>.</param>
public sealed record PhotoProposal(PhotoProposalStatus Status, decimal? Value = null);
