using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>
/// Client for the history of a contract (<c>GET /api/history/contracts/{id}?range=&amp;view=</c>). Server problems
/// become localized messages, never exceptions.
/// </summary>
public sealed class HistoryApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<HistoryApi> logger)
{
    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<UtilityHistoryDto>> GetAsync(Guid contractId, HistoryRangeDto range, HistoryViewDto view, CancellationToken ct = default)
        => _http.SendAsync<UtilityHistoryDto>(
            HttpMethod.Get, $"api/history/contracts/{contractId}?range={range}&view={view}", null, "history", null, null, ct);
}
