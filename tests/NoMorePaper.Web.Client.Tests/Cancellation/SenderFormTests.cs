using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Web.Client.Cancellation;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Cancellation;

/// <summary>The sender fields: the request, the setting to keep, the field ids and the first missing field.</summary>
public sealed class SenderFormTests
{
    private static readonly PostalAddressDto s_address = new("Anna", "Weg 1", "12345", "Stadt");

    [Fact]
    public void TheForm_StartsFromTheStoredSender_OrEmpty()
    {
        var form = SenderForm.From(s_address);
        var empty = SenderForm.From(null);

        Assert.Equal(s_address, form.ToAddress());
        Assert.Equal(new PostalAddressDto("", "", "", ""), empty.ToAddress());
        Assert.Equal(string.Empty, empty.CustomerNumber);
    }

    [Fact]
    public void TheRequest_HasTheKind_TheAddress_AndTheCustomerNumberOnlyWhenGiven()
    {
        var form = SenderForm.From(s_address);

        Assert.Equal(new CancellationRequestDto(CancellationKindDto.Relocation, s_address, null), form.ToRequest(CancellationKindDto.Relocation));
        form.CustomerNumber = "Kd-1";
        Assert.Equal("Kd-1", form.ToRequest(CancellationKindDto.Ordinary).CustomerNumber);
        form.CustomerNumber = "  ";
        Assert.Null(form.ToRequest(CancellationKindDto.Ordinary).CustomerNumber);
    }

    [Fact]
    public void TheSetting_IsNullWhenEveryFieldIsBlank_ElseTheAddress()
    {
        Assert.Null(SenderForm.From(null).ToSetting());
        Assert.Null(new SenderForm { Name = " ", Street = "", PostalCode = " ", City = "" }.ToSetting());
        Assert.Equal(new PostalAddressDto("", "", "", "Stadt"), new SenderForm { City = "Stadt" }.ToSetting());
    }

    [Theory]
    [InlineData(LetterFieldDto.SenderName, "kd-name", "KdName")]
    [InlineData(LetterFieldDto.SenderStreet, "kd-street", "KdStreet")]
    [InlineData(LetterFieldDto.SenderPostalCode, "kd-plz", "KdPostalCode")]
    [InlineData(LetterFieldDto.SenderCity, "kd-city", "KdCity")]
    public void EachField_HasItsInputId_AndItsLabelKey(LetterFieldDto field, string id, string key)
    {
        Assert.Equal(id, SenderForm.FieldId("kd", field));
        Assert.Equal(key, SenderForm.LabelKey(field));
    }

    [Fact]
    public void TheFirstMissingField_IsTheFirstOfTheForm()
    {
        Assert.Null(SenderForm.FirstMissing([]));
        Assert.Equal(LetterFieldDto.SenderStreet, SenderForm.FirstMissing([LetterFieldDto.SenderCity, LetterFieldDto.SenderStreet]));
    }
}
