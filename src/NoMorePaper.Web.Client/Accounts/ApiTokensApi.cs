using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Accounts;

/// <summary>
/// Client for the access keys of the signed-in account for Home Assistant. 409: the account has as many
/// keys as it may have. The key itself comes back once, from <see cref="CreateAsync"/>.
/// </summary>
public sealed class ApiTokensApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<ApiTokensApi> logger)
{
    public const string NameField = "name";

    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<ApiTokenDto[]>> ListAsync(CancellationToken ct = default)
        => _http.SendAsync<ApiTokenDto[]>(HttpMethod.Get, "api/account/api-tokens", null, "api-tokens", null, null, ct);

    public Task<ApiResult<ApiTokenCreatedDto>> CreateAsync(ApiTokenCreateDto token, CancellationToken ct = default)
        => _http.SendAsync<ApiTokenCreatedDto>(HttpMethod.Post, "api/account/api-tokens", token, "api-token-create", Limit, NameField, Refused, ct);

    public Task<ApiResult<bool>> RevokeAsync(Guid id, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Delete, $"api/account/api-tokens/{id}", null, "api-token-revoke", null, null, ct);

    private string? Limit(int status) => status == 409 ? localizer["TokErrorLimit"].Value : null;

    private (string Text, string Field)? Refused(RefusedInput input) =>
        input.Field == NameField ? (localizer["TokErrorName"].Value, NameField) : null;
}
