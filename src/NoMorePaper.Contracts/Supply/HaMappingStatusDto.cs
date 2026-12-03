namespace NoMorePaper.Contracts.Supply;

/// <summary>The status of one assigned sensor after a test.</summary>
public sealed record HaMappingStatusDto(Guid ContractId, HaSensorStatusDto Status);
