namespace NoMorePaper.Contracts.Integration.V1;

/// <summary>
/// A meter value Home Assistant sends (<c>POST /api/v1/readings</c>, token scope "write readings", ADR-0029): one value
/// per meter and day, a second one for the same day replaces it. Fields are only ever added.
/// </summary>
/// <param name="MeterId">The meter, as shown in the app.</param>
/// <param name="Day">The day of the value (Home Assistant's local day).</param>
/// <param name="Value">The meter value in the meter's unit, at least 0, at most three decimal places.</param>
public sealed record ReadingV1Dto(Guid MeterId, DateOnly Day, decimal Value);
