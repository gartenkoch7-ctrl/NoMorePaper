using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Inputs;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>
/// Client for the utility contracts the signed-in account sees (ADR-0014, ADR-0029). 403: the account is not the owner,
/// 409: the step does not fit the contract's state, or the document belongs to another contract; each says so.
/// </summary>
public sealed class ContractsApi(HttpClient http, IStringLocalizer<Strings> localizer, ILogger<ContractsApi> logger)
{
    private readonly InputsHttp _http = new(http, localizer, logger);

    public Task<ApiResult<ContractListDto>> ListAsync(CancellationToken ct = default)
        => _http.SendAsync<ContractListDto>(HttpMethod.Get, "api/contracts", null, "contracts", null, null, ct);

    public Task<ApiResult<ContractDetailDto>> GetAsync(Guid id, CancellationToken ct = default)
        => _http.SendAsync<ContractDetailDto>(HttpMethod.Get, $"api/contracts/{id}", null, "contract", null, null, ct);

    public Task<ApiResult<ContractDetailDto>> CreateAsync(ContractSaveDto contract, CancellationToken ct = default)
        => _http.SendAsync<ContractDetailDto>(HttpMethod.Post, "api/contracts", contract, "contract-create", Refused, null, ct);

    public Task<ApiResult<bool>> EditAsync(Guid id, ContractSaveDto contract, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Put, $"api/contracts/{id}", contract, "contract-edit", Refused, null, ct);

    public Task<ApiResult<bool>> ConfirmAsync(Guid id, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Post, $"api/contracts/{id}/confirm", null, "contract-confirm", Refused, null, ct);

    public Task<ApiResult<bool>> EndAsync(Guid id, DateOnly lastDay, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Post, $"api/contracts/{id}/end", new ContractEndDto(lastDay), "contract-end", Refused, null, ct);

    public Task<ApiResult<bool>> DiscardAsync(Guid id, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Delete, $"api/contracts/{id}", null, "contract-discard", Refused, null, ct);

    public Task<ApiResult<bool>> LinkDocumentAsync(Guid id, Guid documentId, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Post, $"api/contracts/{id}/documents", new ContractDocumentLinkDto(documentId), "contract-link", Linked, null, ct);

    public Task<ApiResult<bool>> UnlinkDocumentAsync(Guid id, Guid documentId, CancellationToken ct = default)
        => _http.SendAsync<bool>(HttpMethod.Delete, $"api/contracts/{id}/documents/{documentId}", null, "contract-unlink", null, null, ct);

    public Task<ApiResult<DeadlineDto>> SetCancellationDeadlineAsync(Guid id, CancellationToken ct = default)
        => _http.SendAsync<DeadlineDto>(HttpMethod.Post, $"api/contracts/{id}/cancellation-deadline", null, "contract-deadline", NoDeadlinePossible, null, ct);

    // Not the owner, or a step that does not fit the state (confirming a confirmed contract, ending an ended one).
    private string? Refused(int status) => status switch
    {
        403 => localizer["CtErrorNotOwner"].Value,
        409 => localizer["CtErrorState"].Value,
        _ => null,
    };

    private string? Linked(int status) => status switch
    {
        404 => localizer["CtErrorDocumentGone"].Value,
        409 => localizer["CtErrorDocumentTaken"].Value,
        _ => Refused(status),
    };

    private string? NoDeadlinePossible(int status) => status == 409 ? localizer["CtErrorNoDeadline"].Value : Refused(status);
}
