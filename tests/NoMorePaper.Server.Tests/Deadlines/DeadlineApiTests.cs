using System.Net;
using System.Net.Http.Json;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Deadlines;

/// <summary>
/// <c>/api/deadlines</c> and <c>/api/documents/{id}/deadlines</c>: lists, adding by hand and every change with
/// its status codes (400 invalid, 403 seen but not editable, 404 hidden or unknown, 409 wrong state).
/// </summary>
public sealed class DeadlineApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheOwner_AddsADeadline_AndSeesItInEveryList()
    {
        var (owner, _) = await api.CreateMemberAsync("deadline-owner", Ct);
        var id = await owner.UploadPdfAsync("rechnung.pdf", isPrivate: true, Ct);
        var due = DeadlineSeed.Today.AddDays(3);

        using var created = await owner.PostAsJsonAsync($"/api/documents/{id}/deadlines", new DeadlineCreateDto(DeadlineKindDto.Payment, due, null, "Strom zahlen"), Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var deadline = (await created.Content.ReadFromJsonAsync<DeadlineDto>(Ct))!;

        Assert.Equal((id, DeadlineKindDto.Payment, due, "Strom zahlen"), (deadline.DocumentId, deadline.Kind, deadline.DueDate, deadline.What));
        Assert.Equal((DeadlineStateDto.Open, false, false, true, false), (deadline.State, deadline.Automatic, deadline.Past, deadline.CanEdit, deadline.InCalendar));
        Assert.Equal((null, null), (deadline.Amount, deadline.Correspondent));
        Assert.Contains(deadline.Id, (await owner.GetFromJsonAsync<DeadlineDto[]>("/api/deadlines", Ct))!.Select(found => found.Id));
        Assert.Equal([deadline.Id], (await owner.GetFromJsonAsync<DeadlineDto[]>($"/api/documents/{id}/deadlines", Ct))!.Select(found => found.Id));
        var upcoming = (await owner.GetFromJsonAsync<UpcomingDeadlinesDto>("/api/deadlines/upcoming", Ct))!;
        Assert.Contains(deadline.Id, upcoming.Next.Select(found => found.Id));
    }

    [Fact]
    public async Task EveryStep_ChangesTheState_AndAWrongStepIsAConflict()
    {
        var (owner, _) = await api.CreateMemberAsync("deadline-steps", Ct);
        var document = await owner.UploadPdfAsync("steps.pdf", isPrivate: false, Ct);
        var id = await api.RecognizeAsync(document, DeadlineKind.Cancellation, DeadlineSeed.Today.AddDays(30));

        Assert.True((await State(owner, document, id)).Automatic);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/deadlines/{id}/confirm", null, Ct)).StatusCode);
        Assert.False((await State(owner, document, id)).Automatic);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/deadlines/{id}/done", null, Ct)).StatusCode);
        Assert.Equal(DeadlineStateDto.Done, (await State(owner, document, id)).State);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync($"/api/deadlines/{id}/done", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync($"/api/deadlines/{id}/dismiss", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/deadlines/{id}/reopen", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync($"/api/deadlines/{id}/reopen", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/deadlines/{id}/dismiss", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync($"/api/deadlines/{id}/confirm", null, Ct)).StatusCode);
        Assert.Equal(DeadlineStateDto.Dismissed, (await State(owner, document, id)).State);
    }

    [Fact]
    public async Task AnEdit_SetsTheValues_AndInvalidOnesAre400()
    {
        var (owner, _) = await api.CreateMemberAsync("deadline-edit", Ct);
        var document = await owner.UploadPdfAsync("edit.pdf", isPrivate: false, Ct);
        var id = await api.RecognizeAsync(document, DeadlineKind.Payment, DeadlineSeed.Today.AddDays(5));
        var day = DeadlineSeed.Today.AddDays(9);

        var edit = new DeadlineChangeDto(DeadlineKindDto.Appointment, day, new TimeOnly(9, 30), "Zahnarzt");
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"/api/deadlines/{id}", edit, Ct)).StatusCode);
        var changed = await State(owner, document, id);
        Assert.Equal((DeadlineKindDto.Appointment, day, new TimeOnly(9, 30), "Zahnarzt", false), (changed.Kind, changed.DueDate, changed.DueTime, changed.What, changed.Automatic));

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/deadlines/{id}", edit with { Kind = DeadlineKindDto.Payment }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/deadlines/{id}", edit with { What = new string('x', 81) }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/deadlines/{id}", edit with { Kind = (DeadlineKindDto)99 }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/documents/{document}/deadlines", new DeadlineCreateDto(DeadlineKindDto.Expiry, day, new TimeOnly(9, 0), null), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync($"/api/deadlines/{Guid.NewGuid()}", edit, Ct)).StatusCode);

        // A missing kind must not become the first kind, a missing day not year 1.
        foreach (var json in new[] { "{\"dueDate\":\"2027-01-04\",\"dueTime\":null,\"what\":null}", "{\"kind\":\"Other\",\"dueTime\":null,\"what\":null}", "null" })
        {
            using var put = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsync($"/api/deadlines/{id}", put, Ct)).StatusCode);
            using var post = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync($"/api/documents/{document}/deadlines", post, Ct)).StatusCode);
        }

        Assert.Equal((DeadlineKindDto.Appointment, day), ((await State(owner, document, id)).Kind, (await State(owner, document, id)).DueDate));
    }

    [Fact]
    public async Task AnotherMember_SeesASharedDeadline_ButGets403_UntilChosenAsEditor()
    {
        var (owner, _) = await api.CreateMemberAsync("deadline-sharer", Ct);
        var (other, otherId) = await api.CreateMemberAsync("deadline-helper", Ct);
        var document = await owner.UploadPdfAsync("geteilt.pdf", isPrivate: false, Ct);
        var id = await api.RecognizeAsync(document, DeadlineKind.Payment, DeadlineSeed.Today.AddDays(2));
        var edit = new DeadlineChangeDto(DeadlineKindDto.Payment, DeadlineSeed.Today.AddDays(3), null, null);

        Assert.False((await State(other, document, id)).CanEdit);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"/api/deadlines/{id}/confirm", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync($"/api/deadlines/{id}", edit, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync($"/api/documents/{document}/deadlines", new DeadlineCreateDto(DeadlineKindDto.Other, edit.DueDate, null, null), Ct)).StatusCode);

        using var chosen = await owner.PutAsJsonAsync($"/api/documents/{document}/editors", new NoMorePaper.Contracts.Classification.SetEditorsRequestDto([otherId]), Ct);
        Assert.Equal(HttpStatusCode.NoContent, chosen.StatusCode);

        Assert.True((await State(other, document, id)).CanEdit);
        Assert.Equal(HttpStatusCode.NoContent, (await other.PostAsync($"/api/deadlines/{id}/done", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task AnotherAccountsPrivateDocument_IsNotFound_ForEveryDeadlineRoute()
    {
        var (owner, _) = await api.CreateMemberAsync("deadline-private", Ct);
        var document = await owner.UploadPdfAsync("geheim.pdf", isPrivate: true, Ct);
        var id = await api.RecognizeAsync(document, DeadlineKind.Payment, DeadlineSeed.Today.AddDays(1));
        using var stranger = api.CreateAdminClient();
        var edit = new DeadlineChangeDto(DeadlineKindDto.Payment, DeadlineSeed.Today, null, null);

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/documents/{document}/deadlines", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/documents/{document}/deadlines", new DeadlineCreateDto(DeadlineKindDto.Other, edit.DueDate, null, null), Ct)).StatusCode);
        foreach (var step in new[] { "confirm", "dismiss", "done", "reopen" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/deadlines/{id}/{step}", null, Ct)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/deadlines/{id}", edit, Ct)).StatusCode);
        Assert.DoesNotContain(id, (await stranger.GetFromJsonAsync<DeadlineDto[]>("/api/deadlines?done=true", Ct))!.Select(found => found.Id));
        Assert.DoesNotContain(id, (await stranger.GetFromJsonAsync<UpcomingDeadlinesDto>("/api/deadlines/upcoming", Ct))!.Next.Select(found => found.Id));
        Assert.Equal(DeadlineStateDto.Open, (await State(owner, document, id)).State);
    }

    [Fact]
    public async Task TheList_HidesDoneDeadlinesUnlessAsked_AndMarksAPastAppointment()
    {
        var (owner, _) = await api.CreateMemberAsync("deadline-list", Ct);
        var document = await owner.UploadPdfAsync("liste.pdf", isPrivate: false, Ct);
        var open = await api.RecognizeAsync(document, DeadlineKind.Payment, DeadlineSeed.Today.AddDays(4));
        var done = await api.RecognizeAsync(document, DeadlineKind.Cancellation, DeadlineSeed.Today.AddDays(6));
        var past = await api.RecognizeAsync(document, DeadlineKind.Appointment, DeadlineSeed.Today.AddDays(-1));
        await owner.PostAsync($"/api/deadlines/{done}/done", null, Ct);

        var openOnly = (await owner.GetFromJsonAsync<DeadlineDto[]>("/api/deadlines", Ct))!.Where(found => found.DocumentId == document).ToList();
        var withDone = (await owner.GetFromJsonAsync<DeadlineDto[]>("/api/deadlines?done=true", Ct))!.Where(found => found.DocumentId == document).ToList();

        Assert.Equal([past, open], openOnly.Select(found => found.Id));
        Assert.Equal([past, open, done], withDone.Select(found => found.Id));
        Assert.Equal([true, false, false], withDone.Select(found => found.Past));
    }

    [Fact]
    public async Task WithoutSignIn_TheDeadlineRoutesAreUnauthorized()
    {
        using var anonymous = api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/deadlines", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/deadlines/upcoming", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/account/deadline-kinds", Ct)).StatusCode);
    }

    private static async Task<DeadlineDto> State(HttpClient client, Guid document, Guid id) =>
        (await client.GetFromJsonAsync<DeadlineDto[]>($"/api/documents/{document}/deadlines", Ct))!.Single(found => found.Id == id);
}
