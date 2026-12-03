using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Accounts;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Readings;

/// <summary>
/// Client for Home Assistant as a meter source (<c>/api/readings/home-assistant</c>). The access token goes out with
/// <see cref="SaveAsync"/> and never comes back. 409: Home Assistant is not set up yet.
/// </summary>
public sealed class HomeAssistantApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<HomeAssistantApi> logger)
{
    public const string AddressField = "address";

    public const string TokenField = "accessToken";

    public const string SensorField = "sensor";

    private const string Root = "api/readings/home-assistant";

    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<HaSourceDto>> GetAsync(CancellationToken ct = default)
        => _http.SendAsync<HaSourceDto>(HttpMethod.Get, Root, null, "ha-source", null, null, ct);

    public Task<ApiResult<bool>> SaveAsync(HaSourceSaveDto source, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Put, Root, source, "ha-source-save", null, null, Refused, ct);

    public Task<ApiResult<bool>> DisconnectAsync(CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Delete, Root, null, "ha-source-delete", null, null, ct);

    public Task<ApiResult<bool>> SetMappingAsync(Guid contractId, string? sensor, CancellationToken ct = default)
        => _http.SendAsync<bool>(
            HttpMethod.Put, $"{Root}/mappings/{contractId}", new HaMappingSaveDto(sensor), "ha-mapping", NotSetUp, null, Refused, ct);

    public Task<ApiResult<HaTestResultDto>> TestAsync(CancellationToken ct = default)
        => _http.SendAsync<HaTestResultDto>(HttpMethod.Post, $"{Root}/test", null, "ha-test", NotSetUp, null, ct);

    private string? NotSetUp(int status) => status == 409 ? localizer["HaErrorNotSetUp"].Value : null;

    private (string Text, string Field)? Refused(RefusedInput input) => input.Field switch
    {
        AddressField => (localizer["HaErrorAddress"].Value, AddressField),
        TokenField => (localizer["HaErrorToken"].Value, TokenField),
        SensorField => (localizer["HaErrorSensor"].Value, SensorField),
        _ => null,
    };
}
