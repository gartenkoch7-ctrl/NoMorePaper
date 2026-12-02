namespace NoMorePaper.Application.Links;

/// <summary>
/// Absolute links into the app for places outside it: calendar events and the integration API (ADR-0028).
/// They work only within the tailnet; the address comes from the setting <c>NoMorePaper:PublicUrl</c>.
/// </summary>
public interface IAppLinks
{
    /// <summary>The viewer page of the document, or <c>null</c> when no valid https address is set.</summary>
    Uri? Document(Guid id);
}
