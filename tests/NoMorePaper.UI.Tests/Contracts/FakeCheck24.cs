using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>
/// In-browser stand-in for the CHECK24 address and the account's addresses beside <see cref="FakeContracts"/>. The link answer
/// follows the real builder's rules: electricity and gas with a postcode of five digits and a consumption give the prefilled
/// address (gas in m³ converted with the factor or 10 kWh per m³), no postcode the fallback, water and district heating no
/// comparison. It records the bodies, so a test sees that nothing but the comparison values was sent.
/// </summary>
internal sealed class FakeCheck24(PostalAddressDto? supplyPoint = null, PostalAddressDto? sender = null)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    /// <summary>Bodies of the link calls, in order.</summary>
    public List<string> LinkBodies { get; } = [];

    public int AddressCalls { get; private set; }

    /// <summary>Answer of the addresses call; anything but 200 means the postcode is unknown.</summary>
    public int AddressesStatus { get; set; } = 200;

    public static PostalAddressDto Address(string postalCode) => new("Anna Beispiel", "Musterweg 12", postalCode, "Beispielstadt");

    /// <summary>How long the addresses call takes, so a test can click again while it runs.</summary>
    public int AddressesDelayMs { get; set; }

    public async Task InstallAsync(IPage page)
    {
        await page.RouteAsync(new Regex(@"/api/addresses$"), async route =>
        {
            AddressCalls++;
            await Task.Delay(AddressesDelayMs);
            await (AddressesStatus != 200
                ? route.FulfillAsync(new RouteFulfillOptions { Status = AddressesStatus, ContentType = "application/problem+json", Body = "{}" })
                : route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = JsonSerializer.Serialize(new AccountAddressesDto(sender, supplyPoint), _json),
                }));
        });
        await page.RouteAsync(new Regex(@"/api/check24/link$"), LinkAsync);
    }

    private Task LinkAsync(IRoute route)
    {
        var body = route.Request.PostData ?? "{}";
        LinkBodies.Add(body);
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var commodity = root.GetProperty("commodity").GetString()!;
        var postal = root.TryGetProperty("postalCode", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()!.Trim() : string.Empty;
        var raw = root.TryGetProperty("yearlyConsumption", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetDecimal() : (decimal?)null;
        var factor = root.TryGetProperty("kilowattHoursPerCubicMetre", out var f) && f.ValueKind == JsonValueKind.Number ? f.GetDecimal() : (decimal?)null;
        var cubic = root.TryGetProperty("consumptionUnit", out var u) && u.GetString() == "CubicMetre";
        var used = cubic ? factor ?? 10m : (decimal?)null;
        var kilowattHours = raw is { } value ? (int)Math.Round(cubic ? value * used!.Value : value, MidpointRounding.AwayFromZero) : (int?)null;
        var path = commodity == "Gas" ? "gas" : "strom";
        var postalValid = postal.Length == 5 && postal.All(char.IsAsciiDigit);
        var approximation = cubic && factor is null && kilowattHours is not null;

        // Same order as Check24LinkBuilder: no comparison, consumption, postcode, fallback, prefilled.
        object answer;
        if (commodity is "Water" or "DistrictHeating")
        {
            answer = new { outcome = "NoComparison", commodity, isApproximation = false };
        }
        else if (kilowattHours is <= 0 or > 1_000_000)
        {
            answer = new { outcome = "Invalid", commodity, yearlyConsumption = kilowattHours, postalCode = postalValid ? postal : null, conversionFactor = used, isApproximation = approximation, problem = "Consumption" };
        }
        else if (postal.Length > 0 && !postalValid)
        {
            answer = new { outcome = "Invalid", commodity, yearlyConsumption = kilowattHours, postalCode = (string?)null, conversionFactor = used, isApproximation = approximation, problem = "PostalCode" };
        }
        else if (postal.Length == 0 || kilowattHours is null)
        {
            answer = new
            {
                outcome = "Fallback", commodity, address = "https://www.check24.de/strom-gas/energievergleich/", yearlyConsumption = kilowattHours,
                postalCode = postalValid ? postal : null, conversionFactor = kilowattHours is null ? null : used, isApproximation = approximation,
            };
        }
        else
        {
            answer = new
            {
                outcome = "Prefilled", commodity, address = $"https://energie.check24.de/ergebnis/{path}/?totalconsumption={kilowattHours}&zipcode={postal}",
                yearlyConsumption = kilowattHours, postalCode = postal, conversionFactor = used, isApproximation = approximation,
            };
        }


        return route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "application/json", Body = JsonSerializer.Serialize(answer, _json) });
    }
}
