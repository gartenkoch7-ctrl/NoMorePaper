using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>
/// In-browser stand-in for the CHECK24 address and the account's addresses beside <see cref="FakeContracts"/>. The link answer
/// follows the real builder's shape for electricity: a postcode of five digits gives the prefilled address, anything else the
/// fallback. It records the bodies, so a test sees that nothing but the comparison values was sent.
/// </summary>
internal sealed class FakeCheck24(PostalAddressDto? supplyPoint = null, PostalAddressDto? sender = null)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    /// <summary>Bodies of the link calls, in order.</summary>
    public List<string> LinkBodies { get; } = [];

    public int AddressCalls { get; private set; }

    public static PostalAddressDto Address(string postalCode) => new("Anna Beispiel", "Musterweg 12", postalCode, "Beispielstadt");

    public async Task InstallAsync(IPage page)
    {
        await page.RouteAsync(new Regex(@"/api/addresses$"), route =>
        {
            AddressCalls++;
            return route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "application/json",
                Body = JsonSerializer.Serialize(new AccountAddressesDto(sender, supplyPoint), _json),
            });
        });
        await page.RouteAsync(new Regex(@"/api/check24/link$"), route =>
        {
            var body = route.Request.PostData ?? "{}";
            LinkBodies.Add(body);
            using var document = JsonDocument.Parse(body);
            var postal = document.RootElement.TryGetProperty("postalCode", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()!.Trim() : string.Empty;
            var consumption = document.RootElement.TryGetProperty("yearlyConsumption", out var c) && c.ValueKind == JsonValueKind.Number ? (int)Math.Round(c.GetDecimal()) : (int?)null;
            var valid = postal.Length == 5 && postal.All(char.IsAsciiDigit) && consumption is > 0;
            object answer = valid
                ? new { outcome = "Prefilled", commodity = "Electricity", address = $"https://energie.check24.de/ergebnis/strom/?totalconsumption={consumption}&zipcode={postal}", yearlyConsumption = consumption, postalCode = postal, isApproximation = false }
                : postal.Length == 0
                    ? new { outcome = "Fallback", commodity = "Electricity", address = "https://www.check24.de/strom-gas/energievergleich/", yearlyConsumption = consumption, postalCode = (string?)null, isApproximation = false }
                    : new { outcome = "Invalid", commodity = "Electricity", address = (string?)null, yearlyConsumption = consumption, postalCode = postal, isApproximation = false, problem = "PostalCode" };
            return route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "application/json", Body = JsonSerializer.Serialize(answer, _json) });
        });
    }
}
