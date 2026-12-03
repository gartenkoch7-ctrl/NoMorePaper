using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Check24;

/// <summary>
/// <c>POST /api/check24/link</c> (ADR-0029): builds the address from commodity, consumption and postcode, stores
/// nothing, calls nobody, and never logs the values.
/// </summary>
public sealed class Check24ApiTests(ApiFixture api) : IAsyncDisposable
{
    private const string Route = "/api/check24/link";

    private readonly CapturedLogs _logs = new();
    private WebApplicationFactory<Program>? _app;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private WebApplicationFactory<Program> App => _app ??= api.WithWebHostBuilder(builder => builder
        .ConfigureLogging(logging => logging.AddProvider(_logs).AddFilter<CapturedLogs>(null, LogLevel.Trace)));

    [Fact]
    public async Task Electricity_AnswersTheFilledInAddress_WithoutLoggingTheValues()
    {
        var client = await MemberAsync("c24-strom");

        var link = await LinkAsync(client, new PriceComparisonRequestDto(CommodityDto.Electricity, 987654m, UnitDto.KilowattHour, "13579", null));

        Assert.Equal(PriceComparisonOutcomeDto.Prefilled, link.Outcome);
        Assert.Equal("https://energie.check24.de/ergebnis/strom/?totalconsumption=987654&zipcode=13579", link.Address!.OriginalString);
        Assert.Equal(987654, link.YearlyConsumption);
        Assert.Contains(_logs.Lines, line => line.Contains(" 1790 ", StringComparison.Ordinal));
        Assert.DoesNotContain(_logs.Lines, line => line.Contains("13579", StringComparison.Ordinal)
            || line.Contains("987654", StringComparison.Ordinal) || line.Contains("check24.de", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GasInCubicMetres_IsConvertedWithTheApproximation()
    {
        var client = await MemberAsync("c24-gas");

        var link = await LinkAsync(client, new PriceComparisonRequestDto(CommodityDto.Gas, 1500m, UnitDto.CubicMetre, "80339", null));

        Assert.Equal("https://energie.check24.de/ergebnis/gas/?totalconsumption=15000&zipcode=80339", link.Address!.OriginalString);
        Assert.Equal(10m, link.ConversionFactor);
        Assert.True(link.IsApproximation);
    }

    [Fact]
    public async Task OtherOutcomes_AreAnsweredWith200_SoTheDialogCanSayThem()
    {
        var client = await MemberAsync("c24-other");

        var water = await LinkAsync(client, new PriceComparisonRequestDto(CommodityDto.Water, 120m, UnitDto.CubicMetre, "80339", null));
        var fallback = await LinkAsync(client, new PriceComparisonRequestDto(CommodityDto.Gas, null, UnitDto.KilowattHour, null, null));
        var invalid = await LinkAsync(client, new PriceComparisonRequestDto(CommodityDto.Electricity, 2500m, UnitDto.KilowattHour, "8033", null));

        Assert.Equal(PriceComparisonOutcomeDto.NoComparison, water.Outcome);
        Assert.Null(water.Address);
        Assert.Equal("https://www.check24.de/strom-gas/energievergleich/", fallback.Address!.OriginalString);
        Assert.Equal(PriceComparisonOutcomeDto.Invalid, invalid.Outcome);
        Assert.Equal(PriceComparisonProblemDto.PostalCode, invalid.Problem);
        Assert.Null(invalid.Address);
    }

    [Theory]
    [InlineData("""{"commodity":"Electricity","yearlyConsumption":2500,"consumptionUnit":"KilowattHour","postalCode":"80339"}""")]
    [InlineData("""{"commodity":"Coal","yearlyConsumption":2500,"consumptionUnit":"KilowattHour","postalCode":"80339","kilowattHoursPerCubicMetre":null}""")]
    [InlineData("""{"commodity":"Electricity","yearlyConsumption":2500,"consumptionUnit":"Litre","postalCode":"80339","kilowattHoursPerCubicMetre":null}""")]
    [InlineData("""{"commodity":7,"yearlyConsumption":2500,"consumptionUnit":"KilowattHour","postalCode":"80339","kilowattHoursPerCubicMetre":null}""")]
    [InlineData("null")]
    [InlineData("{")]
    public async Task ABodyThatIsNoCompleteRequest_Is400(string json)
    {
        var client = await MemberAsync("c24-bad-" + Math.Abs(json.GetHashCode(StringComparison.Ordinal)));
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Route, content, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WithoutSignIn_Is401()
    {
        using var client = App.CreateClient();

        using var response = await client.PostAsJsonAsync(
            Route, new PriceComparisonRequestDto(CommodityDto.Electricity, 2500m, UnitDto.KilowattHour, "80339", null), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private static async Task<PriceComparisonLinkDto> LinkAsync(HttpClient client, PriceComparisonRequestDto request)
    {
        using var response = await client.PostAsJsonAsync(Route, request, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PriceComparisonLinkDto>(Ct))!;
    }

    private async Task<HttpClient> MemberAsync(string userName)
    {
        await api.CreateMemberAsync(userName, Ct);
        var (client, response) = await App.SignInAsync(userName, ApiFixtureExtensions.MemberPassword, Ct);
        using (response)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        return client;
    }
}
