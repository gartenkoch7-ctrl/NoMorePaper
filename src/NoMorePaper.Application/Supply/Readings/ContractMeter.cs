using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>The meter of a contract the account may see, with what the screens say about the contract.</summary>
public sealed record ContractMeter(Meter Meter, Guid ContractId, string Provider, Commodity Commodity);
