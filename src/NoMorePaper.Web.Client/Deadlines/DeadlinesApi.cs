using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// Client for the deadlines the signed-in account sees and for the account setting per kind. 409: the
/// document changed or is being edited meanwhile, so the deadline cannot be changed now.
/// </summary>
public sealed class DeadlinesApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<DeadlinesApi> logger)
{
    private readonly InputsHttp _http = new(http, localizer, logger);

    /// <param name="includeDone">Also the checked-off ones ("Show done"); dismissed ones never come.</param>
    public Task<ApiResult<DeadlineDto[]>> ListAsync(bool includeDone, CancellationToken ct = default)
        => _http.SendAsync<DeadlineDto[]>(HttpMethod.Get, $"api/deadlines?done={(includeDone ? "true" : "false")}", null, "deadlines", null, null, ct);

    public Task<ApiResult<UpcomingDeadlinesDto>> UpcomingAsync(CancellationToken ct = default)
        => _http.SendAsync<UpcomingDeadlinesDto>(HttpMethod.Get, "api/deadlines/upcoming", null, "deadlines-upcoming", null, null, ct);

    public Task<ApiResult<DeadlineDto[]>> ForDocumentAsync(Guid documentId, CancellationToken ct = default)
        => _http.SendAsync<DeadlineDto[]>(HttpMethod.Get, $"api/documents/{documentId}/deadlines", null, "deadlines-document", null, null, ct);

    public Task<ApiResult<DeadlineDto>> AddAsync(Guid documentId, DeadlineCreateDto deadline, CancellationToken ct = default)
        => _http.SendAsync<DeadlineDto>(HttpMethod.Post, $"api/documents/{documentId}/deadlines", deadline, "deadline-add", DocumentChanged, null, ct);

    public Task<ApiResult<bool>> ConfirmAsync(Guid id, CancellationToken ct = default) => PostAsync(id, "confirm", ct);

    public Task<ApiResult<bool>> DismissAsync(Guid id, CancellationToken ct = default) => PostAsync(id, "dismiss", ct);

    public Task<ApiResult<bool>> DoneAsync(Guid id, CancellationToken ct = default) => PostAsync(id, "done", ct);

    public Task<ApiResult<bool>> ReopenAsync(Guid id, CancellationToken ct = default) => PostAsync(id, "reopen", ct);

    public Task<ApiResult<bool>> ChangeAsync(Guid id, DeadlineChangeDto change, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Put, $"api/deadlines/{id}", change, "deadline-change", DeadlineChanged, null, ct);

    public Task<ApiResult<DeadlineKindSettingDto[]>> KindSettingsAsync(CancellationToken ct = default)
        => _http.SendAsync<DeadlineKindSettingDto[]>(HttpMethod.Get, "api/account/deadline-kinds", null, "deadline-kinds", null, null, ct);

    public Task<ApiResult<bool>> SaveKindSettingsAsync(IReadOnlyList<DeadlineKindSettingDto> settings, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Put, "api/account/deadline-kinds", settings, "deadline-kinds-save", null, null, ct);

    private Task<ApiResult<bool>> PostAsync(Guid id, string action, CancellationToken ct)
        => _http.SendAsync<bool>(HttpMethod.Post, $"api/deadlines/{id}/{action}", null, $"deadline-{action}", DeadlineChanged, null, ct);

    // Adding to a document that changed meanwhile.
    private string? DocumentChanged(int status) => status == 409 ? localizer["DlErrorConflict"].Value : null;

    // Changing, confirming, dismissing, checking off or reopening a deadline that changed meanwhile.
    private string? DeadlineChanged(int status) => status == 409 ? localizer["DlErrorState"].Value : null;
}
