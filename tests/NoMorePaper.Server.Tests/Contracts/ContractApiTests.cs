using System.Net;
using System.Net.Http.Json;
using System.Text;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Contracts;

/// <summary>
/// <c>/api/contracts</c>: create, list, read, edit, confirm, end and discard with their status codes (400 invalid, 403 seen
/// but not owned, 404 hidden or unknown, 409 wrong state), and the visibility of private contracts (ADR-0023).
/// </summary>
public sealed class ContractApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheOwner_CreatesAContract_ReadsItBack_AndSeesItInTheList()
    {
        var (owner, _) = await api.CreateMemberAsync("contract-owner", Ct);

        var created = await owner.CreateContractAsync(ContractSeed.Save("Stadtwerke Test"), Ct);

        Assert.Equal(("Stadtwerke Test", ContractStateDto.Active, true, CommodityDto.Electricity), (created.Contract.Provider, created.Contract.State, created.Contract.CanEdit, created.Contract.Commodity));
        Assert.Equal(UnitDto.KilowattHour, created.Contract.Meter!.Unit);
        Assert.Equal(created.Contract.Id, (await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{created.Contract.Id}", Ct))!.Contract.Id);
        var list = (await owner.GetFromJsonAsync<ContractListDto>("/api/contracts", Ct))!;
        Assert.Contains(created.Contract.Id, list.Contracts.Select(row => row.Contract.Id));
    }

    [Fact]
    public async Task AnEdit_SetsTheValues_AndInvalidOnesAre400()
    {
        var (owner, _) = await api.CreateMemberAsync("contract-edit", Ct);
        var id = (await owner.CreateContractAsync(ContractSeed.Save("Alt"), Ct)).Contract.Id;
        var edit = ContractSeed.Save("Neu") with { ContractNumber = "4711", MonthlyPrepayment = new MoneyDto(85.5m, "EUR") };

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"/api/contracts/{id}", edit, Ct)).StatusCode);
        var read = (await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{id}", Ct))!.Contract;
        Assert.Equal(("Neu", "4711", 85.5m), (read.Provider, read.ContractNumber, read.MonthlyPrepayment!.Value));

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/contracts/{id}", edit with { Provider = " " }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/contracts/{id}", edit with { Commodity = CommodityDto.Gas }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/contracts/{id}", edit with { Commodity = (CommodityDto)99 }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync($"/api/contracts/{Guid.NewGuid()}", edit, Ct)).StatusCode);
        foreach (var json in new[] { "null", "{\"provider\":\"X\"}" })
        {
            using var body = new StringContent(json, Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync("/api/contracts", body, Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task APrivateContract_IsHiddenFromOthers_ASharedOneCanBeReadButNotChanged()
    {
        var (owner, _) = await api.CreateMemberAsync("contract-private", Ct);
        var (other, _) = await api.CreateMemberAsync("contract-other", Ct);
        var secret = (await owner.CreateContractAsync(ContractSeed.Save("Geheim") with { IsPrivate = true }, Ct)).Contract.Id;
        var shared = (await owner.CreateContractAsync(ContractSeed.Save("Gemeinsam"), Ct)).Contract.Id;

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/contracts/{secret}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/contracts/{secret}/confirm", null, Ct)).StatusCode);
        var list = (await other.GetFromJsonAsync<ContractListDto>("/api/contracts", Ct))!;
        Assert.DoesNotContain(secret, list.Contracts.Select(row => row.Contract.Id));
        Assert.Contains(shared, list.Contracts.Select(row => row.Contract.Id));

        Assert.False((await other.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{shared}", Ct))!.Contract.CanEdit);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync($"/api/contracts/{shared}", ContractSeed.Save("Fremd"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync($"/api/contracts/{shared}/end", new ContractEndDto(DateOnly.FromDateTime(DateTime.UtcNow)), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"/api/contracts/{shared}", Ct)).StatusCode);
    }

    [Fact]
    public async Task ASuggestion_IsConfirmedOnce_OrDiscarded_AndAConfirmedContractIsNeverDeleted()
    {
        var (owner, ownerId) = await api.CreateMemberAsync("contract-suggest", Ct);
        var confirmed = await api.SuggestContractAsync(ownerId, "Vorschlag A");
        var discarded = await api.SuggestContractAsync(ownerId, "Vorschlag B");

        var suggested = (await owner.GetFromJsonAsync<ContractListDto>("/api/contracts", Ct))!.Contracts.Single(row => row.Contract.Id == confirmed);
        Assert.Equal(ContractStateDto.Suggested, suggested.Contract.State);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/contracts/{confirmed}/confirm", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync($"/api/contracts/{confirmed}/confirm", null, Ct)).StatusCode);
        var read = (await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{confirmed}", Ct))!.Contract;
        Assert.Equal((ContractStateDto.Active, UnitDto.KilowattHour), (read.State, read.Meter!.Unit));
        Assert.Equal(HttpStatusCode.Conflict, (await owner.DeleteAsync($"/api/contracts/{confirmed}", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/contracts/{discarded}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/contracts/{discarded}", Ct)).StatusCode);
    }

    [Fact]
    public async Task End_NeedsAnActiveContract_AndADayNotBeforeItsStart()
    {
        var (owner, _) = await api.CreateMemberAsync("contract-end", Ct);
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30);
        var id = (await owner.CreateContractAsync(ContractSeed.Save("Endet") with { Term = new ContractTermDto(start, 12, 12) }, Ct)).Contract.Id;

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/contracts/{id}/end", new ContractEndDto(start.AddDays(-1)), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/contracts/{id}/end", new ContractEndDto(start.AddDays(20)), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync($"/api/contracts/{id}/end", new ContractEndDto(start.AddDays(25)), Ct)).StatusCode);
        var read = (await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{id}", Ct))!.Contract;
        Assert.Equal((ContractStateDto.Ended, (DateOnly?)start.AddDays(20)), (read.State, read.EndedOn));
    }

    [Fact]
    public async Task Documents_AreLinkedOnce_ARivalGets409_AndAHiddenOneIsNotFound()
    {
        var (owner, _) = await api.CreateMemberAsync("contract-docs", Ct);
        var (other, _) = await api.CreateMemberAsync("contract-docs-other", Ct);
        var first = (await owner.CreateContractAsync(ContractSeed.Save("Eins"), Ct)).Contract.Id;
        var second = (await owner.CreateContractAsync(ContractSeed.Save("Zwei"), Ct)).Contract.Id;
        var document = await owner.UploadPdfAsync("vertrag.pdf", isPrivate: false, Ct);
        var secret = await other.UploadPdfAsync("geheim.pdf", isPrivate: true, Ct);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/contracts/{first}/documents", new ContractDocumentLinkDto(document), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync($"/api/contracts/{second}/documents", new ContractDocumentLinkDto(document), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsJsonAsync($"/api/contracts/{second}/documents", new ContractDocumentLinkDto(secret), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/contracts/{second}/documents", new ContractDocumentLinkDto(Guid.Empty), Ct)).StatusCode);
        Assert.Equal([document], (await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{first}", Ct))!.Documents.Select(link => link.DocumentId));

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/contracts/{first}/documents/{document}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync($"/api/contracts/{first}/documents/{document}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/contracts/{second}/documents", new ContractDocumentLinkDto(document), Ct)).StatusCode);
    }

    [Fact]
    public async Task TheCancellationDate_BecomesADeadline_OnceAndOnlyWithADocument()
    {
        var (owner, _) = await api.CreateMemberAsync("contract-deadline", Ct);
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30);
        var save = ContractSeed.Save("Kündigung") with { Term = new ContractTermDto(start, 24, 12), Notice = new NoticePeriodDto(4, NoticeUnitDto.Weeks) };
        var id = (await owner.CreateContractAsync(save, Ct)).Contract.Id;

        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync($"/api/contracts/{id}/cancellation-deadline", null, Ct)).StatusCode);
        var document = await owner.UploadPdfAsync("kuendigung.pdf", isPrivate: false, Ct);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/contracts/{id}/documents", new ContractDocumentLinkDto(document), Ct)).StatusCode);

        using var created = await owner.PostAsync($"/api/contracts/{id}/cancellation-deadline", null, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var deadline = (await created.Content.ReadFromJsonAsync<DeadlineDto>(Ct))!;
        var window = (await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{id}", Ct))!;
        Assert.Equal((DeadlineKindDto.Cancellation, document, window.Contract.NextCancellation!.LastDay, deadline.Id), (deadline.Kind, deadline.DocumentId, deadline.DueDate, window.CancellationDeadlineId));

        using var again = await owner.PostAsync($"/api/contracts/{id}/cancellation-deadline", null, Ct);
        Assert.Equal(deadline.Id, (await again.Content.ReadFromJsonAsync<DeadlineDto>(Ct))!.Id);
        Assert.Single((await owner.GetFromJsonAsync<DeadlineDto[]>($"/api/documents/{document}/deadlines", Ct))!);
    }
}
