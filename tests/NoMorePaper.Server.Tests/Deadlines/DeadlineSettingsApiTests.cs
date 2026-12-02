using System.Net;
using System.Net.Http.Json;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Deadlines;

/// <summary><c>/api/account/deadline-kinds</c>: one entry per kind, per account; invalid lists are 400.</summary>
public sealed class DeadlineSettingsApiTests(ApiFixture api)
{
    private const string Route = "/api/account/deadline-kinds";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WithoutOwnSettings_EveryKindShowsItsFactorySetting()
    {
        var (member, _) = await api.CreateMemberAsync("kinds-default", Ct);

        var settings = (await member.GetFromJsonAsync<DeadlineKindSettingDto[]>(Route, Ct))!;

        Assert.Equal(Enum.GetValues<DeadlineKindDto>(), settings.Select(setting => setting.Kind));
        Assert.All(settings, setting => Assert.Equal(DeadlineAdoptionDto.AfterConfirmation, setting.Adoption));
        Assert.Equal([3, 14, 1, 30, 7, 7, 3], settings.Select(setting => setting.LeadDays));
    }

    [Fact]
    public async Task AChange_IsSavedForTheAccountOnly()
    {
        var (member, _) = await api.CreateMemberAsync("kinds-own", Ct);
        var (other, _) = await api.CreateMemberAsync("kinds-other", Ct);
        var wanted = (await member.GetFromJsonAsync<DeadlineKindSettingDto[]>(Route, Ct))!
            .Select(setting => setting.Kind == DeadlineKindDto.Payment ? setting with { Adoption = DeadlineAdoptionDto.Never, LeadDays = 0 } : setting)
            .ToList();

        Assert.Equal(HttpStatusCode.NoContent, (await member.PutAsJsonAsync(Route, wanted, Ct)).StatusCode);

        var own = (await member.GetFromJsonAsync<DeadlineKindSettingDto[]>(Route, Ct))!;
        Assert.Equal(new DeadlineKindSettingDto(DeadlineKindDto.Payment, DeadlineAdoptionDto.Never, 0), own[0]);
        Assert.Equal(DeadlineAdoptionDto.AfterConfirmation, (await other.GetFromJsonAsync<DeadlineKindSettingDto[]>(Route, Ct))![0].Adoption);
    }

    [Fact]
    public async Task InvalidLists_AreRefusedWith400_AndChangeNothing()
    {
        var (member, _) = await api.CreateMemberAsync("kinds-invalid", Ct);
        var complete = (await member.GetFromJsonAsync<DeadlineKindSettingDto[]>(Route, Ct))!.ToList();
        var tooLong = complete.Select(setting => setting with { LeadDays = 91 }).ToList();
        var negative = complete.Select(setting => setting with { LeadDays = -1 }).ToList();
        var unknownKind = complete.Select(setting => setting with { Kind = (DeadlineKindDto)99 }).ToList();
        var unknownAdoption = complete.Select(setting => setting with { Adoption = (DeadlineAdoptionDto)99 }).ToList();

        foreach (var body in new[] { tooLong, negative, unknownKind, unknownAdoption, complete.Skip(1).ToList(), [.. complete, complete[0]], [] })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await member.PutAsJsonAsync(Route, body, Ct)).StatusCode);
        }

        // A missing adoption must not turn into the first value (Automatic); missing lead days not into 0.
        var withoutAdoption = "[" + string.Join(',', complete.Select(setting => $"{{\"kind\":\"{setting.Kind}\",\"leadDays\":3}}")) + "]";
        var withoutLeadDays = "[" + string.Join(',', complete.Select(setting => $"{{\"kind\":\"{setting.Kind}\",\"adoption\":\"Never\"}}")) + "]";
        foreach (var json in new[] { "null", withoutAdoption, withoutLeadDays, "{", "[null]" })
        {
            using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.BadRequest, (await member.PutAsync(Route, content, Ct)).StatusCode);
        }

        using var notJson = new StringContent("Payment", System.Text.Encoding.UTF8, "text/plain");
        Assert.Equal(HttpStatusCode.BadRequest, (await member.PutAsync(Route, notJson, Ct)).StatusCode);
        Assert.Equal(complete, (await member.GetFromJsonAsync<DeadlineKindSettingDto[]>(Route, Ct))!);
    }
}
