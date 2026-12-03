using System.Net;
using System.Net.Http.Json;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Contracts;

/// <summary>A private document on a shared contract never shows to anybody but its owner (ADR-0023).</summary>
public sealed class ContractDocumentVisibilityTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task APrivateDocument_OnASharedContract_IsListedOnlyForItsOwner()
    {
        var (owner, _) = await api.CreateMemberAsync("contract-vis-owner", Ct);
        var (other, _) = await api.CreateMemberAsync("contract-vis-other", Ct);
        var contract = (await owner.CreateContractAsync(ContractSeed.Save("Gemeinsam"), Ct)).Contract.Id;
        var open = await owner.UploadPdfAsync("offen.pdf", isPrivate: false, Ct);
        var secret = await owner.UploadPdfAsync("privat.pdf", isPrivate: true, Ct);
        foreach (var document in new[] { open, secret })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/contracts/{contract}/documents", new ContractDocumentLinkDto(document), Ct)).StatusCode);
        }

        var seenByOwner = (await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{contract}", Ct))!.Documents.Select(link => link.DocumentId);
        var seenByOther = (await other.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{contract}", Ct))!.Documents.Select(link => link.DocumentId);

        Assert.Equal([open, secret], seenByOwner.Order());
        Assert.Equal([open], seenByOther);
    }
}
