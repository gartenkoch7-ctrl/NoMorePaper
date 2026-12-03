using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Cancellation;

/// <summary>
/// Client for the cancellation letter of a contract and the account's addresses (ADR-0029). The sender goes in the
/// request body to NoMorePaper's own server only, never in a URL. 403: not the owner; 409: the letter could not be put
/// on the contract.
/// </summary>
public sealed class CancellationApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<CancellationApi> logger)
{
    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<CancellationPreviewDto>> PreviewAsync(Guid contractId, CancellationRequestDto request, CancellationToken ct = default)
        => _http.SendAsync<CancellationPreviewDto>(HttpMethod.Post, $"api/contracts/{contractId}/cancellation/preview", request, "cancellation-preview", Refused, null, ct);

    public Task<ApiResult<CancellationCreatedDto>> CreateAsync(Guid contractId, CancellationRequestDto request, CancellationToken ct = default)
        => _http.SendAsync<CancellationCreatedDto>(HttpMethod.Post, $"api/contracts/{contractId}/cancellation", request, "cancellation-create", Refused, null, ct);

    public Task<ApiResult<AccountAddressesDto>> GetAddressesAsync(CancellationToken ct = default)
        => _http.SendAsync<AccountAddressesDto>(HttpMethod.Get, "api/addresses", null, "addresses", null, null, ct);

    public Task<ApiResult<bool>> SaveAddressesAsync(AccountAddressesDto addresses, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Put, "api/addresses", addresses, "addresses-save", null, null, ct);

    private string? Refused(int status) => status switch
    {
        403 => localizer["KdErrorNotOwner"].Value,
        409 => localizer["KdErrorConflict"].Value,
        _ => null,
    };
}
