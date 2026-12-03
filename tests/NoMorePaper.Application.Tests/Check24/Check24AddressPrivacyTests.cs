using NoMorePaper.Application.Check24;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Check24;

/// <summary>
/// ADR-0029: the address carries the commodity (path), the yearly consumption and the postcode, nothing else. No
/// provider, tariff, price, contract number or name can get into it, because the request has no place for them.
/// </summary>
public sealed class Check24AddressPrivacyTests
{
    public static TheoryData<Commodity, decimal, Unit, string> Samples => new()
    {
        { Commodity.Electricity, 2500m, Unit.KilowattHour, "80339" },
        { Commodity.Electricity, 1m, Unit.KilowattHour, "01067" },
        { Commodity.Gas, 15000m, Unit.KilowattHour, "20095" },
        { Commodity.Gas, 1800m, Unit.CubicMetre, "99998" },
    };

    [Theory]
    [MemberData(nameof(Samples))]
    public void TheAddress_HoldsOnlyCommodityConsumptionAndPostalCode(Commodity commodity, decimal consumption, Unit unit, string postalCode)
    {
        var address = Check24LinkBuilder.Build(new HandoffRequest(commodity, consumption, unit, postalCode)).Address!;

        Assert.Equal(Uri.UriSchemeHttps, address.Scheme);
        Assert.Equal("energie.check24.de", address.Host);
        Assert.Equal(commodity == Commodity.Electricity ? "/ergebnis/strom/" : "/ergebnis/gas/", address.AbsolutePath);
        Assert.Empty(address.Fragment);
        Assert.Empty(address.UserInfo);

        var query = address.Query.TrimStart('?').Split('&').Select(pair => pair.Split('=')).ToList();
        Assert.Equal(["totalconsumption", "zipcode"], query.Select(pair => pair[0]));
        Assert.All(query, pair => Assert.Equal(2, pair.Length));
        Assert.Matches("^[1-9][0-9]*$", query[0][1]);
        Assert.Equal(postalCode, query[1][1]);
    }

    [Fact]
    public void TheFallback_HoldsNoValuesAtAll()
    {
        var address = Check24LinkBuilder.FallbackAddress;

        Assert.Equal("https://www.check24.de/strom-gas/energievergleich/", address.OriginalString);
        Assert.Empty(address.Query);
        Assert.Empty(address.Fragment);
    }

    [Fact]
    public void TheRequest_HasNoPlaceForProviderTariffPriceOrName()
    {
        var properties = typeof(HandoffRequest).GetProperties().Select(property => property.Name).Order(StringComparer.Ordinal);

        Assert.Equal(
            ["Commodity", "ConsumptionUnit", "KilowattHoursPerCubicMetre", "PostalCode", "YearlyConsumption"],
            properties);
    }
}
