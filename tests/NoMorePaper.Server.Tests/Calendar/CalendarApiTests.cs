using System.Net;
using System.Net.Http.Json;
using System.Text;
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
/// <c>/api/account/calendar</c> with iCloud faked: connect, state, disconnect, the refusals the form shows at
/// its fields, and that the Apple ID and password reach iCloud and the encrypted store, never an answer or a log.
/// </summary>
public sealed class CalendarApiTests(ApiFixture api) : IAsyncDisposable
{
    private const string Route = "/api/account/calendar";
    private const string AppleId = "anna.kalender@example.com";
    private const string Password = "wxyz-qrst-mnop-ijkl";

    private readonly FakeICloud _icloud = new();
    private readonly CapturedLogs _logs = new();
    private WebApplicationFactory<Program>? _app;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private WebApplicationFactory<Program> App => _app ??= api.WithWebHostBuilder(builder => builder
        .ConfigureLogging(logging => logging.AddProvider(_logs).AddFilter<CapturedLogs>(null, LogLevel.Trace))
        .ConfigureServices(services => services.AddSingleton<ICalendarClient>(_icloud)));

    [Fact]
    public async Task Connecting_TriesICloud_ThenTheStateSaysOk_WithoutAppleIdOrPassword()
    {
        var (client, id) = await MemberAsync("cal-connect");

        Assert.Equal(new CalendarConnectionDto(CalendarStatusDto.NotConnected, null, 0), await client.GetFromJsonAsync<CalendarConnectionDto>(Route, Ct));

        using var connected = await client.PutAsJsonAsync(Route, new CalendarConnectRequestDto($" {AppleId} ", Password), Ct);
        Assert.Equal(HttpStatusCode.NoContent, connected.StatusCode);
        Assert.Equal(new CalendarCredentials(AppleId, Password), _icloud.LastCredentials);

        using var state = await client.GetAsync(Route, Ct);
        var body = await state.Content.ReadAsStringAsync(Ct);
        Assert.Equal(new CalendarConnectionDto(CalendarStatusDto.Ok, null, 0), await state.Content.ReadFromJsonAsync<CalendarConnectionDto>(Ct));
        Assert.DoesNotContain("anna", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("wxyz", body, StringComparison.Ordinal);

        var secret = (await StoredAsync(id))!.Secret;
        Assert.DoesNotContain(Password, Encoding.UTF8.GetString(secret), StringComparison.Ordinal);
        Assert.DoesNotContain(AppleId, Encoding.UTF8.GetString(secret), StringComparison.Ordinal);
        AssertNotLogged();
    }

    [Fact]
    public async Task ARefusedPassword_IsSaidAtThePasswordField_AndNothingIsStored()
    {
        var (client, id) = await MemberAsync("cal-auth");
        _icloud.FailDiscover = CalendarProblem.Auth;

        using var response = await client.PutAsJsonAsync(Route, new CalendarConnectRequestDto(AppleId, Password), Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"appPassword\":[\"auth\"]", body, StringComparison.Ordinal);
        Assert.DoesNotContain("wxyz", body, StringComparison.Ordinal);
        Assert.Null(await StoredAsync(id));
        AssertNotLogged();
    }

    [Theory]
    [InlineData(CalendarProblem.Network)]
    [InlineData(CalendarProblem.NoCalendar)]
    public async Task ICloudOutOfReach_IsSaidAtTheAppleIdField(CalendarProblem problem)
    {
        var (client, id) = await MemberAsync($"cal-reach-{problem}".ToLowerInvariant());
        _icloud.FailDiscover = problem;

        using var response = await client.PutAsJsonAsync(Route, new CalendarConnectRequestDto(AppleId, Password), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"appleId\":[\"unreachable\"]", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Null(await StoredAsync(id));
    }

    [Fact]
    public async Task MissingValues_AreRefused_WithoutAskingICloud()
    {
        var (client, _) = await MemberAsync("cal-invalid");

        using var empty = await client.PutAsJsonAsync(Route, new CalendarConnectRequestDto(AppleId, "  "), Ct);
        using var none = await client.PutAsync(Route, JsonContent.Create<CalendarConnectRequestDto?>(null), Ct);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (empty.StatusCode, none.StatusCode));
        Assert.Contains("\"appPassword\":[\"invalid\"]", await empty.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Contains("\"appleId\":[\"invalid\"]", await none.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Null(_icloud.LastCredentials);
    }

    [Fact]
    public async Task Disconnecting_TakesTheEventsOut_ButICloudOutOfReachKeepsTheConnection()
    {
        var (client, id) = await MemberAsync("cal-disconnect");
        using (var connected = await client.PutAsJsonAsync(Route, new CalendarConnectRequestDto(AppleId, Password), Ct))
        {
            Assert.Equal(HttpStatusCode.NoContent, connected.StatusCode);
        }

        await RememberEventAsync(id);
        _icloud.FailDelete = CalendarProblem.Network;
        using (var unreachable = await client.DeleteAsync(Route, Ct))
        {
            Assert.Equal(HttpStatusCode.BadGateway, unreachable.StatusCode);
        }

        Assert.Equal(1, (await client.GetFromJsonAsync<CalendarConnectionDto>(Route, Ct))!.EventCount);

        _icloud.FailDelete = null;
        using var disconnected = await client.DeleteAsync(Route, Ct);
        using var again = await client.DeleteAsync(Route, Ct);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (disconnected.StatusCode, again.StatusCode));
        Assert.Null(await StoredAsync(id));
        Assert.Equal(CalendarStatusDto.NotConnected, (await client.GetFromJsonAsync<CalendarConnectionDto>(Route, Ct))!.Status);
        AssertNotLogged();
    }

    [Fact]
    public async Task WithoutSignIn_NothingIsAnswered()
    {
        using var client = App.CreateClient();

        using var response = await client.GetAsync(Route, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private async Task<(HttpClient Client, Guid Id)> MemberAsync(string userName)
    {
        var (_, id) = await api.CreateMemberAsync(userName, Ct);
        var (client, response) = await App.SignInAsync(userName, ApiFixtureExtensions.MemberPassword, Ct);
        using (response)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        return (client, id);
    }

    private async Task<CalendarConnection?> StoredAsync(Guid accountId)
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICalendarStore>().GetAsync(accountId, Ct);
    }

    private async Task RememberEventAsync(Guid accountId)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ICalendarStore>();
        var basis = (await store.GetAsync(accountId, Ct))!;
        var deadline = Guid.CreateVersion7();
        var saved = await store.SaveEventAsync(
            basis, new SyncedCalendarEvent(deadline, _icloud.EventAddress(basis.Calendar, deadline), "\"v1\"", new string('a', 64)), DateTimeOffset.UtcNow, Ct);
        Assert.True(saved);
    }

    private void AssertNotLogged()
    {
        Assert.NotEmpty(_logs.Lines);
        Assert.All(_logs.Lines, line =>
        {
            Assert.DoesNotContain("anna", line, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("wxyz", line, StringComparison.Ordinal);
            Assert.DoesNotContain("icloud.com", line, StringComparison.Ordinal);
        });
    }
}
