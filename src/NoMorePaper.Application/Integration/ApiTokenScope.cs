namespace NoMorePaper.Application.Integration;

/// <summary>
/// What an API token may do (ADR-0028, ADR-0029). The scopes do not overlap: a token has exactly one. Stored by name,
/// so members may be added but never renamed.
/// </summary>
public enum ApiTokenScope
{
    /// <summary>Only reads <c>GET /api/v1/*</c> (M5); the factory default and every token from before M6.</summary>
    Read,

    /// <summary>Only sends meter readings, <c>POST /api/v1/readings</c> (M6); reads nothing.</summary>
    WriteReadings,
}
