using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Calendar;
using NoMorePaper.Web.Client.Accounts;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Calendar;

/// <summary>
/// Client for the signed-in account iCloud calendar. Connecting is refused with 400 and the reason
/// <c>auth</c> (Apple ID or password not accepted) or <c>unreachable</c> (iCloud could not be reached).
/// </summary>
public sealed class CalendarApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<CalendarApi> logger)
{
    public const string AppleIdField = "appleId";
    public const string PasswordField = "appPassword";

    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<CalendarConnectionDto>> StatusAsync(CancellationToken ct = default)
        => _http.SendAsync<CalendarConnectionDto>(HttpMethod.Get, "api/account/calendar", null, "calendar", null, null, ct);

    public Task<ApiResult<bool>> ConnectAsync(CalendarConnectRequestDto request, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Put, "api/account/calendar", request, "calendar-connect", null, null, Refused, ct);

    public Task<ApiResult<bool>> DisconnectAsync(CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Delete, "api/account/calendar", null, "calendar-disconnect", null, null, ct);

    private (string Text, string Field)? Refused(RefusedInput input) => input.Word switch
    {
        "auth" => (localizer["CalErrorAuth"].Value, PasswordField),
        "unreachable" => (localizer["CalErrorUnreachable"].Value, AppleIdField),
        _ => null,
    };
}
