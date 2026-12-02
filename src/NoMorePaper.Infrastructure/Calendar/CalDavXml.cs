using System.Xml;
using System.Xml.Linq;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// The XML of WebDAV and CalDAV (RFC 4918, RFC 4791, RFC 5397): request bodies and the reading of a
/// multistatus answer. Reading allows no DTD and no external entities.
/// </summary>
internal static class CalDavXml
{
    public static readonly XNamespace Dav = "DAV:";
    public static readonly XNamespace CalDav = "urn:ietf:params:xml:ns:caldav";

    /// <summary>An answer larger than this is no answer of a calendar with a household's deadlines.</summary>
    private const long MaxCharacters = 32L * 1024 * 1024;

    private static readonly XmlReaderSettings s_readerSettings = new()
    {
        Async = true,
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxCharacters,
        IgnoreComments = true,
    };

    private static readonly XmlReaderSettings s_syncReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxCharacters,
        IgnoreComments = true,
    };

    public static string PrincipalQuery() => Propfind(Dav + "current-user-principal");

    public static string HomeQuery() => Propfind(CalDav + "calendar-home-set");

    public static string CalendarsQuery() => Propfind(Dav + "resourcetype", Dav + "displayname", CalDav + "supported-calendar-component-set");

    /// <summary>A new calendar for events only, named <paramref name="displayName"/> (RFC 4791, 5.3.1).</summary>
    public static string MakeCalendar(string displayName) => Serialize(new XElement(
        CalDav + "mkcalendar",
        new XAttribute(XNamespace.Xmlns + "D", Dav),
        new XAttribute(XNamespace.Xmlns + "C", CalDav),
        new XElement(
            Dav + "set",
            new XElement(
                Dav + "prop",
                new XElement(Dav + "displayname", displayName),
                new XElement(CalDav + "supported-calendar-component-set", new XElement(CalDav + "comp", new XAttribute("name", "VEVENT")))))));

    /// <summary>The versions of all events of a calendar (RFC 4791, 7.8), without their content.</summary>
    public static string EtagsQuery() => Serialize(new XElement(
        CalDav + "calendar-query",
        new XAttribute(XNamespace.Xmlns + "D", Dav),
        new XAttribute(XNamespace.Xmlns + "C", CalDav),
        new XElement(Dav + "prop", new XElement(Dav + "getetag")),
        new XElement(
            CalDav + "filter",
            new XElement(CalDav + "comp-filter", new XAttribute("name", "VCALENDAR"), new XElement(CalDav + "comp-filter", new XAttribute("name", "VEVENT"))))));

    /// <summary>The responses of a multistatus answer, each with the properties the server found (status 200).</summary>
    /// <exception cref="XmlException">The answer is no XML or no multistatus.</exception>
    public static async Task<IReadOnlyList<Response>> ReadMultistatusAsync(string body, CancellationToken cancellationToken)
    {
        using var text = new StringReader(body);
        using var reader = XmlReader.Create(text, s_readerSettings);
        var document = await XDocument.LoadAsync(reader, LoadOptions.None, cancellationToken).ConfigureAwait(false);
        if (document.Root?.Name != Dav + "multistatus")
        {
            throw new XmlException("The answer is no multistatus.");
        }

        return document.Root.Elements(Dav + "response")
            .Select(response => new Response(
                ((string?)response.Element(Dav + "href"))?.Trim() ?? "",
                new XElement(Dav + "prop", response.Elements(Dav + "propstat")
                    .Where(propstat => IsOk((string?)propstat.Element(Dav + "status")))
                    .SelectMany(propstat => propstat.Elements(Dav + "prop").Elements()))))
            .Where(response => response.Href.Length > 0)
            .ToList();
    }

    /// <summary>The first <c>href</c> inside <paramref name="property"/> of any response, e.g. the principal.</summary>
    public static string? FirstHref(IEnumerable<Response> responses, XName property) => responses
        .Select(response => ((string?)response.Properties.Element(property)?.Element(Dav + "href"))?.Trim())
        .FirstOrDefault(href => !string.IsNullOrEmpty(href));

    /// <summary>
    /// The href of the calendar for events called <paramref name="displayName"/> (any case), or <c>null</c>. A
    /// list of reminders (VTODO only) with that name is no such calendar; without a component set it takes all.
    /// </summary>
    public static string? CalendarNamed(IEnumerable<Response> responses, string displayName) => responses
        .Where(response => response.Properties.Element(Dav + "resourcetype")?.Element(CalDav + "calendar") is not null)
        .Where(response => response.Properties.Element(CalDav + "supported-calendar-component-set") is not { } components
            || components.Elements(CalDav + "comp").Any(comp => string.Equals((string?)comp.Attribute("name"), "VEVENT", StringComparison.OrdinalIgnoreCase)))
        .FirstOrDefault(response => string.Equals(
            ((string?)response.Properties.Element(Dav + "displayname"))?.Trim(), displayName, StringComparison.OrdinalIgnoreCase))
        ?.Href;

    /// <summary>Href and version of every response that has a version (events; the calendar itself has none).</summary>
    public static IEnumerable<(string Href, string ETag)> Etags(IEnumerable<Response> responses) => responses
        .Select(response => (response.Href, ETag: ((string?)response.Properties.Element(Dav + "getetag"))?.Trim()))
        .Where(found => !string.IsNullOrEmpty(found.ETag))
        .Select(found => (found.Href, found.ETag!));

    /// <summary>
    /// The failed precondition of a <c>DAV:error</c> answer (RFC 4918, 16), e.g. <c>no-uid-conflict</c>; <c>null</c> when
    /// the answer is none. Only a plain lower-case name of up to 40 characters, so the log gets nothing else.
    /// </summary>
    public static string? ErrorCondition(string body)
    {
        try
        {
            using var text = new StringReader(body);
            using var reader = XmlReader.Create(text, s_syncReaderSettings);
            var root = XDocument.Load(reader).Root;
            return root?.Name == Dav + "error"
                ? root.Elements().Select(element => element.Name.LocalName).FirstOrDefault(IsPlainName) ?? "error"
                : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static bool IsPlainName(string name) =>
        name.Length is > 0 and <= 40 && name.All(character => character is (>= 'a' and <= 'z') or '-');

    // "HTTP/1.1 200 OK"; a propstat without status is not trusted.
    private static bool IsOk(string? status) =>
        status?.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries) is [_, "200", ..];

    private static string Propfind(params XName[] properties) => Serialize(new XElement(
        Dav + "propfind",
        new XAttribute(XNamespace.Xmlns + "D", Dav),
        new XAttribute(XNamespace.Xmlns + "C", CalDav),
        new XElement(Dav + "prop", properties.Select(property => new XElement(property)))));

    private static string Serialize(XElement root) =>
        new XDocument(new XDeclaration("1.0", "utf-8", null), root).Declaration + "\n" + root.ToString(SaveOptions.DisableFormatting);

    /// <summary>One response of a multistatus answer.</summary>
    /// <param name="Href">The resource as the server wrote it, often relative to the request.</param>
    /// <param name="Properties">A <c>prop</c> element with every property found (status 200).</param>
    public sealed record Response(string Href, XElement Properties);
}
