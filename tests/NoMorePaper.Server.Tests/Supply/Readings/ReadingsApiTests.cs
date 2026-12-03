using System.Net;
using System.Net.Http.Json;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Server.Tests.Hosting;
using NoMorePaper.Server.Tests.Integration;
using Xunit;

namespace NoMorePaper.Server.Tests.Supply.Readings;

/// <summary>The measurement page's API behind the cookie: list, store by hand, ask back odd values, visibility.</summary>
public sealed class ReadingsApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task AValueByHand_IsStoredAndListedWithItsSourceAndStatus()
    {
        var (member, id) = await api.CreateMemberAsync("readings-hand", Ct);
        var (contractId, _) = await api.AddContractAsync(id);

        var empty = await member.GetFromJsonAsync<ContractReadingsDto>($"/api/readings/contracts/{contractId}", Ct);
        Assert.Equal(("Stadtwerke Beispielstadt", CommodityDto.Electricity, UnitDto.KilowattHour), (empty!.Provider, empty.Commodity, empty.Meter.Unit));
        Assert.Empty(empty.Recent);

        using var saved = await member.PostAsJsonAsync($"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today, 12874m, FromPhoto: false), Ct);
        var result = await saved.Content.ReadFromJsonAsync<ReadingSaveResultDto>(Ct);
        Assert.Equal((ReadingSaveOutcomeDto.Added, 12874m), (result!.Outcome, result.Reading!.Value));

        var listed = await member.GetFromJsonAsync<ContractReadingsDto>($"/api/readings/contracts/{contractId}", Ct);
        var row = Assert.Single(listed!.Recent);
        Assert.Equal((ReadingSourceDto.Manual, ReadingStatusDto.Checked), (row.Reading.Source, row.Status));
    }

    [Fact]
    public async Task AnOddValue_IsAskedBackFirst_AndStoredOnceConfirmed()
    {
        var (member, id) = await api.CreateMemberAsync("readings-odd", Ct);
        var (contractId, _) = await api.AddContractAsync(id);
        await member.PostAsJsonAsync($"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today.AddDays(-10), 1000m, false), Ct);

        using var asked = await member.PostAsJsonAsync($"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today, 900m, false), Ct);
        var question = await asked.Content.ReadFromJsonAsync<ReadingSaveResultDto>(Ct);
        Assert.Equal((ReadingSaveOutcomeDto.NeedsConfirmation, ReadingWarningDto.LowerThanEarlier, 1000m), (question!.Outcome, question.Warning, question.ReferenceValue));
        Assert.Single((await member.GetFromJsonAsync<ContractReadingsDto>($"/api/readings/contracts/{contractId}", Ct))!.Recent);

        using var confirmed = await member.PostAsJsonAsync(
            $"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today, 900m, false, ConfirmedUnusual: true), Ct);
        Assert.Equal(ReadingSaveOutcomeDto.Added, (await confirmed.Content.ReadFromJsonAsync<ReadingSaveResultDto>(Ct))!.Outcome);
        Assert.Equal(2, (await member.GetFromJsonAsync<ContractReadingsDto>($"/api/readings/contracts/{contractId}", Ct))!.Recent.Length);
    }

    [Fact]
    public async Task RefusedValues_AreValidationProblemsOnTheirField()
    {
        var (member, id) = await api.CreateMemberAsync("readings-refused", Ct);
        var (contractId, _) = await api.AddContractAsync(id);

        using var negative = await member.PostAsJsonAsync($"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today, -5m, false), Ct);
        using var future = await member.PostAsJsonAsync($"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today.AddDays(40), 5m, false), Ct);
        using var photo = await member.PostAsJsonAsync($"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today, 5m, true, Guid.CreateVersion7()), Ct);

        foreach (var (response, field) in new[] { (negative, "value"), (future, "day"), (photo, "documentId") })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task APrivateContract_IsInvisibleToOtherMembers_ButASharedOneIsNot()
    {
        var (owner, ownerId) = await api.CreateMemberAsync("readings-owner", Ct);
        var (other, _) = await api.CreateMemberAsync("readings-other", Ct);
        var (privateContract, _) = await api.AddContractAsync(ownerId, isPrivate: true);
        var (sharedContract, _) = await api.AddContractAsync(ownerId);

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/readings/contracts/{privateContract}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/readings/contracts/{privateContract}", Ct)).StatusCode);
        using var post = await other.PostAsJsonAsync($"/api/readings/contracts/{privateContract}", new ReadingCreateDto(Today, 5m, false), Ct);
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync($"/api/readings/contracts/{sharedContract}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/readings/contracts/{Guid.CreateVersion7()}", Ct)).StatusCode);
    }

    [Fact]
    public async Task ThePhotoProposal_ForAnUnknownPhoto_IsNotFound_AndNeedsSignIn()
    {
        var (member, id) = await api.CreateMemberAsync("readings-photo", Ct);
        var (contractId, _) = await api.AddContractAsync(id);

        using var unknown = await member.GetAsync($"/api/readings/contracts/{contractId}/photo-proposal?documentId={Guid.CreateVersion7()}", Ct);
        using var anonymous = await api.CreateClient().GetAsync($"/api/readings/contracts/{contractId}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task ThePhotoProposal_ForAnUploadedPhoto_IsPendingUntilTheOcrRan_AndAPhotoValueKeepsItsDocument()
    {
        var (member, id) = await api.CreateMemberAsync("readings-photo-ok", Ct);
        var (contractId, _) = await api.AddContractAsync(id);
        var photo = await member.UploadPdfAsync("zaehler.pdf", isPrivate: false, Ct);

        var proposal = await member.GetFromJsonAsync<MeterPhotoProposalDto>($"/api/readings/contracts/{contractId}/photo-proposal?documentId={photo}", Ct);
        Assert.Equal(MeterPhotoStatusDto.Pending, proposal!.Status);

        using var saved = await member.PostAsJsonAsync($"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today, 12874m, true, photo), Ct);
        var result = await saved.Content.ReadFromJsonAsync<ReadingSaveResultDto>(Ct);
        Assert.Equal((ReadingSourceDto.Photo, photo), (result!.Reading!.Source, result.Reading.DocumentId));
    }
}
