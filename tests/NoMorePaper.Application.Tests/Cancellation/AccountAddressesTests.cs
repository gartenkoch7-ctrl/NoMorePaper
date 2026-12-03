using NoMorePaper.Application.Cancellation;
using Xunit;

namespace NoMorePaper.Application.Tests.Cancellation;

/// <summary>The supply point's postcode that price comparisons and contracts ask for.</summary>
public sealed class AccountAddressesTests
{
    private static PostalAddress Address(string code) => new("Anna", "Weg 1", code, "Stadt");

    [Fact]
    public void ThePostalCode_IsTheSupplyPoints_WhenThereIsOne()
    {
        Assert.Equal("54321", new AccountAddresses(Address("12345"), Address(" 54321 ")).SupplyPostalCode);
    }

    [Fact]
    public void ThePostalCode_IsTheSenders_WithoutASupplyPoint()
    {
        Assert.Equal("12345", new AccountAddresses(Address("12345"), null).SupplyPostalCode);
    }

    [Fact]
    public void ThereIsNoPostalCode_WithoutAddresses_OrWithAnEmptyOne()
    {
        Assert.Null(AccountAddresses.None.SupplyPostalCode);
        Assert.Null(new AccountAddresses(Address(" "), null).SupplyPostalCode);
    }

    [Fact]
    public void AnAddress_KnowsItsLimits_AndWhenItIsEmpty()
    {
        Assert.True(Address("12345").IsWithinLimits);
        Assert.False(Address(new string('1', PostalAddress.MaxPostalCodeLength + 1)).IsWithinLimits);
        Assert.False(new PostalAddress(new string('a', PostalAddress.MaxLength + 1), "", "", "").IsWithinLimits);
        Assert.True(new PostalAddress("", " ", "", "").IsEmpty);
        Assert.False(Address("1").IsEmpty);
    }

    [Fact]
    public void TheSenderProfile_FromTheSettings_HasNoCustomerNumber_AndIsEmptyWithoutASender()
    {
        var kept = SenderProfile.From(new AccountAddresses(Address("12345"), null));
        var none = SenderProfile.From(AccountAddresses.None);

        Assert.Equal("12345", kept.Address.PostalCode);
        Assert.Null(kept.CustomerNumber);
        Assert.True(none.Address.IsEmpty);
        Assert.False(new SenderProfile(Address("1"), new string('9', SenderProfile.MaxCustomerNumberLength + 1)).IsWithinLimits);
    }
}
