using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Supply.Alerts;

/// <summary>
/// Client for the notes about contracts: <c>GET /api/contracts/{id}/alerts</c> and <c>GET|PUT /api/alert-settings</c>
/// (M6 track G). Server problems become localized messages, never exceptions.
/// </summary>
public sealed class AlertsApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<AlertsApi> logger)
{
    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<List<ContractAlertDto>>> GetAlertsAsync(Guid contractId, CancellationToken ct = default)
        => _http.SendAsync<List<ContractAlertDto>>(HttpMethod.Get, $"api/contracts/{contractId}/alerts", null, "contract-alerts", null, null, ct);

    public Task<ApiResult<AlertSettingsDto>> GetSettingsAsync(CancellationToken ct = default)
        => _http.SendAsync<AlertSettingsDto>(HttpMethod.Get, "api/alert-settings", null, "alert-settings", null, null, ct);

    public Task<ApiResult<bool>> SaveSettingsAsync(AlertSettingsDto settings, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Put, "api/alert-settings", settings, "alert-settings-save", null, null, ct);
}
