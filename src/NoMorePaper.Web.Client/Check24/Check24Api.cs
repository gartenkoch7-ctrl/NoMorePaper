using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Check24;

/// <summary>
/// Client for the CHECK24 address (ADR-0029). It goes to NoMorePaper's own server only, with the values in the body;
/// CHECK24 itself is opened by the user's browser through the link, never by this client.
/// </summary>
public sealed class Check24Api(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<Check24Api> logger)
{
    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<PriceComparisonLinkDto>> LinkAsync(PriceComparisonRequestDto request, CancellationToken ct = default)
        => _http.SendAsync<PriceComparisonLinkDto>(HttpMethod.Post, "api/check24/link", request, "check24-link", null, null, ct);
}
