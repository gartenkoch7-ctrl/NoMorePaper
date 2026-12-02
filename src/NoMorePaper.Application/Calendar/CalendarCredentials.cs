namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Apple ID and app-specific password of an account's iCloud calendar (ADR-0012). Stored only encrypted
/// (<c>SecretPurposes.CalendarPassword</c>), held in memory for one sync or check, never logged.
/// </summary>
/// <param name="AppleId">The Apple ID (an e-mail address).</param>
/// <param name="AppPassword">An app-specific password made for NoMorePaper at appleid.apple.com.</param>
public sealed record CalendarCredentials(string AppleId, string AppPassword)
{
    // The generated ToString would print both; nothing may carry them into a log or a test report by accident.
    public override string ToString() => nameof(CalendarCredentials);
}
