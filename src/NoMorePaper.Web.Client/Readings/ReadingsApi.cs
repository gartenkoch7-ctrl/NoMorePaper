using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Accounts;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Readings;

/// <summary>
/// Client for the meter values of a contract (<c>/api/readings/contracts/{id}</c>): the latest values, storing a value
/// by hand or from a photo, and the proposal from a photo. Server problems become localized messages, never exceptions.
/// </summary>
public sealed class ReadingsApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<ReadingsApi> logger)
{
    public const string ValueField = "value";

    public const string DayField = "day";

    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<ContractReadingsDto>> GetAsync(Guid contractId, CancellationToken ct = default)
        => _http.SendAsync<ContractReadingsDto>(HttpMethod.Get, $"api/readings/contracts/{contractId}", null, "readings", null, null, ct);

    public Task<ApiResult<ReadingSaveResultDto>> SaveAsync(Guid contractId, ReadingCreateDto reading, CancellationToken ct = default)
        => _http.SendAsync<ReadingSaveResultDto>(
            HttpMethod.Post, $"api/readings/contracts/{contractId}", reading, "reading-save", null, null, Refused, ct);

    public Task<ApiResult<MeterPhotoProposalDto>> PhotoProposalAsync(Guid contractId, Guid documentId, CancellationToken ct = default)
        => _http.SendAsync<MeterPhotoProposalDto>(
            HttpMethod.Get, $"api/readings/contracts/{contractId}/photo-proposal?documentId={documentId}", null, "reading-photo", null, null, ct);

    private (string Text, string Field)? Refused(RefusedInput input) => input.Field switch
    {
        ValueField => (localizer["ReadErrorValue"].Value, ValueField),
        DayField => (localizer["ReadErrorDay"].Value, DayField),
        _ => null,
    };
}
