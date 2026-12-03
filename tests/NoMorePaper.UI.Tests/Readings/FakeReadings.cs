using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Readings;

/// <summary>
/// An in-browser stand-in for the readings API of one contract's meter (M6 track E): it lists the values, takes a hand value
/// (a value above <see cref="UnusualAbove"/> needs the confirmation first, like the server's plausibility check) and can
/// fail the list call, so a test sees what happens when the refresh after a save does not come through.
/// </summary>
internal sealed class FakeReadings
{
    public const decimal UnusualAbove = 100000m;

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private static readonly object _invalidValue = new { errors = new { value = new[] { "invalid" } } };
    private readonly List<ReadingRowDto> _rows =
    [
        new(new ReadingDto(Guid.NewGuid(), new DateOnly(2026, 11, 30), 12345m, ReadingSourceDto.Manual, false, null), ReadingStatusDto.Checked, null),
    ];

    public Guid ContractId { get; } = Guid.NewGuid();

    /// <summary>The saving calls as the bodies the page sent.</summary>
    public List<string> Bodies { get; } = [];

    /// <summary>Answer of the list call; anything but 200 shows the load error.</summary>
    public int ReadStatus { get; set; } = 200;

    /// <summary>The list call fails from the first save on (the value is stored, the refresh is not).</summary>
    public bool FailReadAfterSave { get; set; }

    /// <summary>Answer of the save call for a refused field: 200 saves, 400 refuses the value.</summary>
    public int SaveStatus { get; set; } = 200;

    public async Task<BrowserSession> OpenAsync(ServerFixture server, string culture = SupportedCultures.German)
    {
        var accounts = new FakeAccounts();
        var contracts = FakeContracts.Sample();
        return await server.OpenAsync($"/vertraege/{ContractId}/messung", culture, signedIn: true, prepare: async page =>
        {
            await page.Clock.SetFixedTimeAsync(FakeContracts.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "T12:00:00");
            await accounts.InstallAsync(page, signedIn: true);
            await contracts.InstallAsync(page);
            await page.RouteAsync(new Regex(@"/api/readings/contracts/[0-9a-f-]{36}$"), HandleAsync);
        });
    }

    private Task HandleAsync(IRoute route)
    {
        var request = route.Request;
        if (request.Method == "GET")
        {
            var meter = new MeterDto(Guid.NewGuid(), UnitDto.KilowattHour, "Z-42", null);
            var data = new ContractReadingsDto(ContractId, "Vattenfall", CommodityDto.Electricity, meter, [.. _rows]);
            return ReadStatus != 200 ? JsonAsync(route, ReadStatus, new { }) : JsonAsync(route, 200, data);
        }

        Bodies.Add(request.PostData ?? string.Empty);
        if (SaveStatus != 200)
        {
            return JsonAsync(route, SaveStatus, _invalidValue);
        }

        var create = JsonSerializer.Deserialize<ReadingCreateDto>(request.PostData!, _json)!;
        if (create.Value > UnusualAbove && !create.ConfirmedUnusual)
        {
            return JsonAsync(route, 200, new ReadingSaveResultDto(ReadingSaveOutcomeDto.NeedsConfirmation, null, ReadingWarningDto.UnusuallyLarge, new DateOnly(2026, 11, 30), 12345m));
        }

        var reading = new ReadingDto(Guid.NewGuid(), create.Day, create.Value, ReadingSourceDto.Manual, false, null);
        _rows.Insert(0, new ReadingRowDto(reading, ReadingStatusDto.Checked, null));
        if (FailReadAfterSave)
        {
            ReadStatus = 500;
        }

        return JsonAsync(route, 200, new ReadingSaveResultDto(ReadingSaveOutcomeDto.Added, reading));
    }

    private static Task JsonAsync(IRoute route, int status, object body) => route.FulfillAsync(new RouteFulfillOptions
    {
        Status = status,
        ContentType = status >= 400 ? "application/problem+json" : "application/json",
        Body = JsonSerializer.Serialize(body, _json),
    });
}
