namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>The settings of Home Assistant as a meter source, for the signed-in account; never the token.</summary>
/// <param name="BaseAddress"><c>null</c> while no source is set up.</param>
public sealed record HaSourceView(string? BaseAddress, bool HasToken, IReadOnlyList<HaMapping> Mappings);
