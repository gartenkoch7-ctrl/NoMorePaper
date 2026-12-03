using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Contracts.Calendar;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Calendar;

/// <summary>
/// <c>DELETE /api/members/{id}</c> of a member with a connected iCloud calendar: its events are taken out before the
/// account goes; iCloud out of reach does not stop the removal, the database removes the connection with the account.
/// </summary>
public sealed class MemberCalendarRemovalTests(ApiFixture api) : IAsyncDisposable
{
    private readonly FakeICloud _icloud = new();
    private readonly CapturedLogs _logs = new();
    private WebApplicationFactory<Program>? _app;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private WebApplicationFactory<Program> App => _app ??= api.WithWebHostBuilder(builder => builder
        .ConfigureLogging(logging => logging.AddProvider(_logs).AddFilter<CapturedLogs>(null, LogLevel.Trace))
        .ConfigureServices(services => services.AddSingleton<ICalendarClient>(_icloud)));

    [Fact]
    public async Task RemovingAMember_TakesItsEventsOut_AndICloudOutOfReachDoesNotStopIt()
    {
        var reachable = await ConnectedMemberAsync("cal-removed");
        var address = await RememberEventAsync(reachable);
        var offline = await ConnectedMemberAsync("cal-removed-offline");
        await RememberEventAsync(offline);
        var (admin, signIn) = await App.SignInAsync(ApiFixture.AdminUserName, ApiFixture.AdminPassword, Ct);
        using (signIn)
        {
            Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);
        }

        using (var removed = await admin.DeleteAsync($"/api/members/{reachable}", Ct))
        {
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        }

        Assert.Equal([address], _icloud.Deleted);
        Assert.Null(await StoredAsync(reachable));

        _icloud.FailDelete = CalendarProblem.Network;
        using var unreachable = await admin.DeleteAsync($"/api/members/{offline}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, unreachable.StatusCode);
        Assert.Null(await StoredAsync(offline));
        Assert.Contains(_logs.Lines, line => line.Contains(" 5115 ", StringComparison.Ordinal)
            && line.Contains("unreachable; events left in it, at most: 1", StringComparison.Ordinal));
        Assert.Single(_icloud.Deleted);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private async Task<Guid> ConnectedMemberAsync(string userName)
    {
        var (_, id) = await api.CreateMemberAsync(userName, Ct);
        var (client, response) = await App.SignInAsync(userName, ApiFixtureExtensions.MemberPassword, Ct);
        using (client)
        using (response)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            using var connected = await client.PutAsJsonAsync(
                "/api/account/calendar", new CalendarConnectRequestDto("berta@example.com", "abcd-efgh-ijkl-mnop"), Ct);
            Assert.Equal(HttpStatusCode.NoContent, connected.StatusCode);
        }

        return id;
    }

    private async Task<CalendarConnection?> StoredAsync(Guid accountId)
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICalendarStore>().GetAsync(accountId, Ct);
    }

    private async Task<Uri> RememberEventAsync(Guid accountId)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ICalendarStore>();
        var basis = (await store.GetAsync(accountId, Ct))!;
        var deadline = Guid.CreateVersion7();
        var address = _icloud.EventAddress(basis.Calendar, deadline);
        Assert.True(await store.SaveEventAsync(
            basis, new SyncedCalendarEvent(deadline, address, "\"v1\"", new string('a', 64)), DateTimeOffset.UtcNow, Ct));
        return address;
    }
}
