using System.Net;
using System.Net.Http.Json;
using System.Text;
using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Documents;
using NoMorePaper.Server.Tests.Contracts;
using NoMorePaper.Server.Tests.Hosting;
using PdfSharp.Pdf.IO;
using Xunit;

namespace NoMorePaper.Server.Tests.Cancellation;

/// <summary>
/// <c>POST /api/contracts/{id}/cancellation[/preview]</c> (M6 track E): the letter as text, the PDF as a document on the
/// contract with the contract's visibility (ADR-0023), a missing sender value blocks the PDF, only the owner prepares one.
/// </summary>
public sealed class CancellationApiTests(ApiFixture api)
{
    private static readonly PostalAddressDto s_sender = new("Anna Beispiel", "Musterweg 12", "12345", "Beispielstadt");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ContractSaveDto Save(string provider, bool isPrivate = false) =>
        ContractSeed.Save(provider) with
        {
            ContractNumber = "1234-567",
            IsPrivate = isPrivate,
            Term = new ContractTermDto(new DateOnly(2025, 1, 1), 12, 12),
            Notice = new NoticePeriodDto(6, NoticeUnitDto.Weeks),
        };

    private static CancellationRequestDto Request(CancellationKindDto kind = CancellationKindDto.Ordinary, PostalAddressDto? sender = null) =>
        new(kind, sender ?? s_sender, "Kd-4471");

    [Fact]
    public async Task ThePreview_IsTheLetterAsText_WithNothingMissing()
    {
        var (owner, _) = await api.CreateMemberAsync("cancel-preview", Ct);
        var id = (await owner.CreateContractAsync(Save("Stadtwerke Vorschau"), Ct)).Contract.Id;

        using var response = await owner.PostAsJsonAsync($"/api/contracts/{id}/cancellation/preview", Request(), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<CancellationPreviewDto>(Ct))!;
        Assert.Empty(preview.Missing);
        Assert.StartsWith("Anna Beispiel\nMusterweg 12\n12345 Beispielstadt\nKundennummer: Kd-4471\n", preview.Text, StringComparison.Ordinal);
        Assert.Contains("Stadtwerke Vorschau", preview.Text, StringComparison.Ordinal);
        Assert.Contains("Stromvertrag, Vertragsnummer 1234-567 ordentlich zum ", preview.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", preview.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePreview_NamesTheMissingSenderValues_AndTheOtherKinds_UseTheirOwnTemplate()
    {
        var (owner, _) = await api.CreateMemberAsync("cancel-missing", Ct);
        var id = (await owner.CreateContractAsync(Save("Stadtwerke Fehlt"), Ct)).Contract.Id;
        var empty = new PostalAddressDto("", "Musterweg 12", "", "Beispielstadt");

        var missing = await Preview(owner, id, Request(CancellationKindDto.PriceIncrease, empty));
        var relocation = await Preview(owner, id, Request(CancellationKindDto.Relocation));

        Assert.Equal([LetterFieldDto.SenderName, LetterFieldDto.SenderPostalCode], missing.Missing);
        Assert.Contains("Sonderkündigung", missing.Text, StringComparison.Ordinal);
        Assert.Contains("wegen Umzugs", relocation.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePdf_IsADocumentOnTheContract_ThatOpens_AndIsSharedWithASharedContract()
    {
        var (owner, _) = await api.CreateMemberAsync("cancel-create", Ct);
        var (other, _) = await api.CreateMemberAsync("cancel-create-other", Ct);
        var id = (await owner.CreateContractAsync(Save("Stadtwerke Schreiben"), Ct)).Contract.Id;

        using var response = await owner.PostAsJsonAsync($"/api/contracts/{id}/cancellation", Request(), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var documentId = (await response.Content.ReadFromJsonAsync<CancellationCreatedDto>(Ct))!.DocumentId;
        var linked = (await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{id}", Ct))!.Documents.Single();
        Assert.Equal(documentId, linked.DocumentId);
        Assert.False(linked.Suggested);
        Assert.StartsWith("Kündigung Stadtwerke Schreiben ", linked.Title, StringComparison.Ordinal);
        var detail = (await owner.GetFromJsonAsync<DocumentDetailDto>($"/api/documents/{documentId}", Ct))!;
        Assert.False(detail.IsPrivate);
        Assert.Equal(documentId, (await other.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{id}", Ct))!.Documents.Single().DocumentId);
        var pdf = await owner.GetByteArrayAsync($"/api/documents/{documentId}/files/original", Ct);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5), StringComparison.Ordinal);
        using var stream = new MemoryStream(pdf);
        Assert.Equal(1, PdfReader.Open(stream, PdfDocumentOpenMode.Import).PageCount);
    }

    [Fact]
    public async Task ThePdfOfAPrivateContract_IsPrivate_AndHiddenFromOthers()
    {
        var (owner, _) = await api.CreateMemberAsync("cancel-private", Ct);
        var (other, _) = await api.CreateMemberAsync("cancel-private-other", Ct);
        var id = (await owner.CreateContractAsync(Save("Stadtwerke Privat", isPrivate: true), Ct)).Contract.Id;

        using var response = await owner.PostAsJsonAsync($"/api/contracts/{id}/cancellation", Request(CancellationKindDto.Relocation), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var documentId = (await response.Content.ReadFromJsonAsync<CancellationCreatedDto>(Ct))!.DocumentId;
        Assert.True((await owner.GetFromJsonAsync<DocumentDetailDto>($"/api/documents/{documentId}", Ct))!.IsPrivate);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/documents/{documentId}", Ct)).StatusCode);
    }

    [Fact]
    public async Task AMissingSenderValue_BlocksThePdf_AndNothingIsStored()
    {
        var (owner, _) = await api.CreateMemberAsync("cancel-blocked", Ct);
        var id = (await owner.CreateContractAsync(Save("Stadtwerke Blockiert"), Ct)).Contract.Id;

        using var response = await owner.PostAsJsonAsync($"/api/contracts/{id}/cancellation", Request(sender: s_sender with { Name = " " }), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{id}", Ct))!.Documents);
    }

    [Fact]
    public async Task OnlyTheOwnerPreparesALetter_APrivateContractOfAnotherIsNotFound()
    {
        var (owner, _) = await api.CreateMemberAsync("cancel-owner", Ct);
        var (other, _) = await api.CreateMemberAsync("cancel-stranger", Ct);
        var shared = (await owner.CreateContractAsync(Save("Gemeinsam"), Ct)).Contract.Id;
        var secret = (await owner.CreateContractAsync(Save("Geheim", isPrivate: true), Ct)).Contract.Id;

        foreach (var route in new[] { "cancellation", "cancellation/preview" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync($"/api/contracts/{shared}/{route}", Request(), Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"/api/contracts/{secret}/{route}", Request(), Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"/api/contracts/{Guid.NewGuid()}/{route}", Request(), Ct)).StatusCode);
        }

        Assert.Empty((await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{shared}", Ct))!.Documents);
    }

    [Fact]
    public async Task AnInvalidBody_Is400()
    {
        var (owner, _) = await api.CreateMemberAsync("cancel-invalid", Ct);
        var id = (await owner.CreateContractAsync(Save("Stadtwerke Ungültig"), Ct)).Contract.Id;
        var tooLong = s_sender with { City = new string('x', 101) };

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/contracts/{id}/cancellation", Request(sender: tooLong), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/contracts/{id}/cancellation/preview", Request((CancellationKindDto)99), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/contracts/{id}/cancellation/preview", Request() with { CustomerNumber = new string('9', 65) }, Ct)).StatusCode);
        foreach (var json in new[] { "null", "{\"kind\":\"Ordinary\"}", "{\"sender\":{\"name\":\"A\",\"street\":\"B\",\"postalCode\":\"1\",\"city\":\"C\"},\"customerNumber\":null}" })
        {
            using var body = new StringContent(json, Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync($"/api/contracts/{id}/cancellation/preview", body, Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task WithoutSignIn_TheRoutesAnswer401()
    {
        using var client = api.CreateClient();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync($"/api/contracts/{id}/cancellation", Request(), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync($"/api/contracts/{id}/cancellation/preview", Request(), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/addresses", Ct)).StatusCode);
    }

    private static async Task<CancellationPreviewDto> Preview(HttpClient client, Guid id, CancellationRequestDto request)
    {
        using var response = await client.PostAsJsonAsync($"/api/contracts/{id}/cancellation/preview", request, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CancellationPreviewDto>(Ct))!;
    }
}
