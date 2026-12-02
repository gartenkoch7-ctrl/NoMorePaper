namespace NoMorePaper.Contracts.Calendar;

/// <summary>
/// Connects the signed-in account's iCloud calendar (<c>PUT /api/account/calendar</c>). Both are stored
/// encrypted and never returned or logged.
/// </summary>
/// <param name="AppleId">The Apple ID (an e-mail address).</param>
/// <param name="AppPassword">An app-specific password made for NoMorePaper at appleid.apple.com.</param>
public sealed record CalendarConnectRequestDto(string AppleId, string AppPassword)
{
    // The generated ToString would print both; nothing may carry them into a log by accident.
    public override string ToString() => nameof(CalendarConnectRequestDto);
}
