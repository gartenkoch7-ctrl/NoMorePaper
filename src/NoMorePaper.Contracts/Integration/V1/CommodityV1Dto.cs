using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Integration.V1;

/// <summary>
/// Commodity of a contract in the integration API v1; serialized as its name. Its own type, so the app's commodities can
/// change without breaking v1: members are only ever added (ADR-0028, F12).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CommodityV1Dto>))]
public enum CommodityV1Dto
{
    Electricity,
    Gas,
    Water,
    DistrictHeating,
}
