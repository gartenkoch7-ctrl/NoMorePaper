namespace NoMorePaper.Contracts.Supply;

/// <summary>The meter of a contract and its latest values, newest first (<c>GET /api/readings/contracts/{id}</c>).</summary>
/// <param name="Provider">The contract's provider, for the page's heading.</param>
/// <param name="Commodity">The contract's commodity.</param>
public sealed record ContractReadingsDto(Guid ContractId, string Provider, CommodityDto Commodity, MeterDto Meter, ReadingRowDto[] Recent);
