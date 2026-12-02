namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>
/// Answers of a CalDAV service, made up after RFC 4791 and RFC 5397 in the shape iCloud is described to send
/// (principal on the root host, calendars on a numbered sibling host). No real account, no real ids.
/// </summary>
internal static class CalDavAnswers
{
    public const string Root = "https://caldav.example.test/";
    /// <summary>The home as the service writes it, with the default port spelled out.</summary>
    public const string HomeHref = "https://p42-caldav.example.test:443/123456789/calendars/";

    /// <summary>The home as <see cref="Uri.AbsoluteUri"/> spells it.</summary>
    public const string Home = "https://p42-caldav.example.test/123456789/calendars/";
    public const string OwnCalendar = Home + "8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11/";

    public const string Principal = """
        <?xml version="1.0" encoding="UTF-8"?>
        <multistatus xmlns="DAV:">
          <response>
            <href>/</href>
            <propstat>
              <prop><current-user-principal><href>/123456789/principal/</href></current-user-principal></prop>
              <status>HTTP/1.1 200 OK</status>
            </propstat>
          </response>
        </multistatus>
        """;

    public const string HomeSet = """
        <?xml version="1.0" encoding="UTF-8"?>
        <D:multistatus xmlns:D="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav">
          <D:response>
            <D:href>/123456789/principal/</D:href>
            <D:propstat>
              <D:prop>
                <C:calendar-home-set><D:href>https://p42-caldav.example.test:443/123456789/calendars/</D:href></C:calendar-home-set>
              </D:prop>
              <D:status>HTTP/1.1 200 OK</D:status>
            </D:propstat>
          </D:response>
        </D:multistatus>
        """;

    public const string NoPrincipal = """
        <?xml version="1.0" encoding="UTF-8"?>
        <multistatus xmlns="DAV:">
          <response>
            <href>/</href>
            <propstat><prop><current-user-principal/></prop><status>HTTP/1.1 404 Not Found</status></propstat>
          </response>
        </multistatus>
        """;

    /// <summary>
    /// The collections under the home: the home itself, two calendars and, optionally, the own one; that one
    /// names its components when <paramref name="ownComponents"/> is given (e.g. <c>VTODO</c> for a reminders list).
    /// </summary>
    public static string Calendars(string? ownName = "NoMorePaper", string? ownComponents = null) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <multistatus xmlns="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav">
          <response>
            <href>/123456789/calendars/</href>
            <propstat><prop><resourcetype><collection/></resourcetype></prop><status>HTTP/1.1 200 OK</status></propstat>
            <propstat><prop><displayname/></prop><status>HTTP/1.1 404 Not Found</status></propstat>
          </response>
          <response>
            <href>/123456789/calendars/home/</href>
            <propstat>
              <prop><resourcetype><collection/><C:calendar/></resourcetype><displayname>Privat</displayname></prop>
              <status>HTTP/1.1 200 OK</status>
            </propstat>
          </response>
          <response>
            <href>/123456789/calendars/inbox/</href>
            <propstat>
              <prop><resourcetype><collection/><C:schedule-inbox/></resourcetype><displayname>NoMorePaper</displayname></prop>
              <status>HTTP/1.1 200 OK</status>
            </propstat>
          </response>
          {(ownName is null ? "" : $"""
          <response>
            <href>/123456789/calendars/8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11/</href>
            <propstat>
              <prop>
                <resourcetype><collection/><C:calendar/></resourcetype><displayname>{ownName}</displayname>
                {(ownComponents is null ? "" : $"<C:supported-calendar-component-set><C:comp name=\"{ownComponents}\"/></C:supported-calendar-component-set>")}
              </prop>
              <status>HTTP/1.1 200 OK</status>
            </propstat>
          </response>
          """)}
        </multistatus>
        """;

    /// <summary>A calendar-query answer: the calendar itself, two events and one without a version.</summary>
    public const string Etags = """
        <?xml version="1.0" encoding="UTF-8"?>
        <multistatus xmlns="DAV:">
          <response>
            <href>/123456789/calendars/8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11/</href>
            <propstat><prop><getetag/></prop><status>HTTP/1.1 404 Not Found</status></propstat>
          </response>
          <response>
            <href>/123456789/calendars/8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11/11111111-1111-1111-1111-111111111111.ics</href>
            <propstat><prop><getetag>"C=101@U=a1b2"</getetag></prop><status>HTTP/1.1 200 OK</status></propstat>
          </response>
          <response>
            <href>https://p42-caldav.example.test:443/123456789/calendars/8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11/22222222-2222-2222-2222-222222222222.ics</href>
            <propstat><prop><getetag>"C=102@U=a1b2"</getetag></prop><status>HTTP/1.1 200 OK</status></propstat>
          </response>
          <response>
            <href>/123456789/calendars/8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11/broken.ics</href>
            <propstat><prop><getetag/></prop><status>HTTP/1.1 404 Not Found</status></propstat>
          </response>
        </multistatus>
        """;
}
