using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using NoMorePaper.Contracts.Integration.V1;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Server.Tests.Classification;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Integration;

/// <summary>
/// What <c>/api/v1</c> shows (ADR-0028, F13, F14): shared documents' deadlines, the account's private ones only
/// with the token's switch, never another account's private ones or the trash; only kind, date, title and link.
/// </summary>
[Collection(HouseholdWideCounts.Name)]
public sealed class IntegrationApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Deadlines_ShowWhatTheTokenSees_WithoutAmountsOrDescriptions()
    {
        var (owner, _) = await api.CreateMemberAsync("v1-owner", Ct);
        var (other, _) = await api.CreateMemberAsync("v1-other", Ct);
        var sender = await owner.CreateEntryAsync("correspondents", "Stadtwerke Zebrafink", Ct);
        var shared = await owner.UploadPdfAsync("v1-geteilt.pdf", isPrivate: false, Ct);
        await api.ClassifyAsync(shared, Recognition.Fields(correspondentId: sender));
        var ownPrivate = await owner.UploadPdfAsync("v1-privat.pdf", isPrivate: true, Ct);
        var othersPrivate = await other.UploadPdfAsync("v1-fremd-privat.pdf", isPrivate: true, Ct);
        var trashed = await owner.UploadPdfAsync("v1-papierkorb.pdf", isPrivate: false, Ct);

        var today = IntegrationSeed.Today;
        var sharedDeadline = await api.AddDeadlineAsync(shared, DeadlineKind.Payment, today.AddDays(10), confirm: true, new Money(84.2m, "EUR"));
        var privateDeadline = await api.AddDeadlineAsync(ownPrivate, DeadlineKind.Cancellation, today.AddDays(20), confirm: true);
        var othersDeadline = await api.AddDeadlineAsync(othersPrivate, DeadlineKind.Payment, today.AddDays(5), confirm: true);
        var trashedDeadline = await api.AddDeadlineAsync(trashed, DeadlineKind.Payment, today.AddDays(5), confirm: true);
        var unconfirmed = await api.AddDeadlineAsync(shared, DeadlineKind.Submission, today.AddDays(4), confirm: false);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/documents/{trashed}/trash", null, Ct)).StatusCode);

        var withoutPrivate = (await owner.CreateApiTokenAsync("Ohne Privates", includePrivate: false, Ct)).Secret;
        var withPrivate = (await owner.CreateApiTokenAsync("Mit Privatem", includePrivate: true, Ct)).Secret;
        var othersToken = (await other.CreateApiTokenAsync("Anderes Konto", includePrivate: true, Ct)).Secret;

        var sharedOnly = await DeadlinesAsync(withoutPrivate);
        var includingPrivate = await DeadlinesAsync(withPrivate);
        var seenByOther = await DeadlinesAsync(othersToken);

        Assert.Contains(sharedOnly, deadline => deadline.Id == sharedDeadline);
        Assert.DoesNotContain(sharedOnly, deadline => deadline.Id == privateDeadline);
        Assert.Contains(includingPrivate, deadline => deadline.Id == privateDeadline);
        Assert.Contains(seenByOther, deadline => deadline.Id == sharedDeadline);
        Assert.DoesNotContain(seenByOther, deadline => deadline.Id == privateDeadline);
        Assert.Contains(seenByOther, deadline => deadline.Id == othersDeadline);
        foreach (var list in new[] { sharedOnly, includingPrivate })
        {
            Assert.DoesNotContain(list, deadline => deadline.Id == othersDeadline);
        }

        // Neither the trash nor an automatically recognized deadline (adoption after confirmation) reach anybody.
        foreach (var list in new[] { sharedOnly, includingPrivate, seenByOther })
        {
            Assert.DoesNotContain(list, deadline => deadline.Id == trashedDeadline || deadline.Id == unconfirmed);
        }

        var payment = Assert.Single(sharedOnly, deadline => deadline.Id == sharedDeadline);
        Assert.Equal(
            new DeadlineV1Dto(sharedDeadline, DeadlineKindV1Dto.Payment, today.AddDays(10), null, "Zahlung: Stadtwerke Zebrafink", null,
                today.AddDays(7), Confirmed: true, Overdue: false),
            payment);
        using var jsonClient = api.TokenClient(withoutPrivate);
        var json = await jsonClient.GetStringAsync("/api/v1/deadlines", Ct);
        Assert.Contains("\"kind\":\"Payment\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"amount\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("84.2", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Geheime Beschreibung", json, StringComparison.Ordinal);
        Assert.DoesNotContain("v1-geteilt", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Summary_CountsTheAccountsPrivateDocumentsOnlyWithTheSwitch()
    {
        var (owner, _) = await api.CreateMemberAsync("v1-summary", Ct);
        var ownPrivate = await owner.UploadPdfAsync("v1-summary-privat.pdf", isPrivate: true, Ct);
        var reviewPrivate = await owner.UploadPdfAsync("v1-summary-pruefen.pdf", isPrivate: true, Ct);
        await api.ClassifyAsync(reviewPrivate, Recognition.Fields());
        var today = IntegrationSeed.Today;
        await api.AddDeadlineAsync(ownPrivate, DeadlineKind.Payment, today.AddDays(-2), confirm: false);
        await api.AddDeadlineAsync(ownPrivate, DeadlineKind.Appointment, today.AddDays(-2), confirm: true);
        await api.AddDeadlineAsync(ownPrivate, DeadlineKind.Expiry, today.AddDays(30), confirm: false);
        using var withPrivate = api.TokenClient((await owner.CreateApiTokenAsync("Mit Privatem", true, Ct)).Secret);
        using var withoutPrivate = api.TokenClient((await owner.CreateApiTokenAsync("Ohne Privates", false, Ct)).Secret);

        // The collection runs alone, so the only difference between the two tokens is the account's private documents.
        var including = (await withPrivate.GetFromJsonAsync<SummaryV1Dto>("/api/v1/summary", Ct))!;
        var excluding = (await withoutPrivate.GetFromJsonAsync<SummaryV1Dto>("/api/v1/summary", Ct))!;

        Assert.Equal(2, including.NewDocuments7Days - excluding.NewDocuments7Days);
        Assert.Equal(2, including.OpenDeadlines - excluding.OpenDeadlines);
        Assert.Equal(1, including.OverdueDeadlines - excluding.OverdueDeadlines);
        Assert.Equal(1, including.ToReview - excluding.ToReview);
    }

    [Fact]
    public async Task Links_UseTheAppsAddress_WhenItIsSet()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["NoMorePaper:PublicUrl"] = "https://nomorepaper.example.ts.net" })));
        var (owner, _) = await api.CreateMemberAsync("v1-links", Ct);
        var document = await owner.UploadPdfAsync("v1-link.pdf", isPrivate: false, Ct);
        var deadline = await api.AddDeadlineAsync(document, DeadlineKind.Payment, IntegrationSeed.Today.AddDays(3), confirm: true);
        var secret = (await owner.CreateApiTokenAsync("Home Assistant", false, Ct)).Secret;

        using var client = app.TokenClient(secret);
        using var response = await client.GetAsync("/api/v1/deadlines", Ct);
        var listed = await response.Content.ReadFromJsonAsync<DeadlineV1Dto[]>(Ct);

        Assert.Equal((true, true), (response.Headers.CacheControl?.Private, response.Headers.CacheControl?.NoStore));

        var found = Assert.Single(listed!, item => item.Id == deadline);
        Assert.Equal(new Uri($"https://nomorepaper.example.ts.net/dokumente/{document}"), found.Link);
    }

    private async Task<DeadlineV1Dto[]> DeadlinesAsync(string secret)
    {
        using var client = api.TokenClient(secret);
        using var response = await client.GetAsync("/api/v1/deadlines", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DeadlineV1Dto[]>(Ct))!;
    }
}
