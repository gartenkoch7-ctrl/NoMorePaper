using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Accounts;

/// <summary>What an API token may do (ADR-0028, ADR-0029); a token has exactly one scope. Serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ApiTokenScopeDto>))]
public enum ApiTokenScopeDto
{
    /// <summary>Only reads <c>GET /api/v1/*</c>; the factory default.</summary>
    Read,

    /// <summary>Only sends meter readings, <c>POST /api/v1/readings</c>.</summary>
    WriteReadings,
}
