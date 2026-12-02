using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Integration;

/// <summary>API tokens through the API, deadlines straight into the database (the Worker's part).</summary>
internal static class IntegrationSeed
{
    /// <summary>The server's day: the integration API counts by the host's local day.</summary>
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Creates a token as the signed-in account of <paramref name="client"/>.</summary>
    public static async Task<ApiTokenCreatedDto> CreateApiTokenAsync(
        this HttpClient client, string name, bool includePrivate, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync("/api/account/api-tokens", new ApiTokenCreateDto(name, includePrivate), cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiTokenCreatedDto>(cancellationToken))!;
    }

    /// <summary>A client without cookies that sends <paramref name="secret"/> as <c>Authorization: Bearer</c>.</summary>
    public static HttpClient TokenClient(this WebApplicationFactory<Program> app, string secret)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        return client;
    }

    /// <summary>A recognized deadline of the document, confirmed when <paramref name="confirm"/>.</summary>
    public static async Task<Guid> AddDeadlineAsync(
        this ApiFixture api, Guid documentId, DeadlineKind kind, DateOnly dueDate, bool confirm, Money? amount = null)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var deadline = Deadline.Recognize(documentId, kind, dueDate, null, "Geheime Beschreibung", amount, DateTimeOffset.UtcNow);
        if (confirm)
        {
            deadline.Confirm(DateTimeOffset.UtcNow);
        }

        db.Deadlines.Add(deadline);
        await db.SaveChangesAsync();
        return deadline.Id;
    }
}
