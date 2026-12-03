using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Web.Client.Cancellation;

/// <summary>
/// The sender fields as typed on the cancellation page and in the settings: one place for the field ids, the labels' keys
/// and the request. Pure logic. The address is personal data and never logged.
/// </summary>
public sealed class SenderForm
{
    public string Name { get; set; } = string.Empty;

    public string Street { get; set; } = string.Empty;

    public string PostalCode { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public string CustomerNumber { get; set; } = string.Empty;

    /// <summary>The form for the sender of the account; empty without one.</summary>
    public static SenderForm From(PostalAddressDto? sender) => new()
    {
        Name = sender?.Name ?? string.Empty,
        Street = sender?.Street ?? string.Empty,
        PostalCode = sender?.PostalCode ?? string.Empty,
        City = sender?.City ?? string.Empty,
    };

    public PostalAddressDto ToAddress() => new(Name, Street, PostalCode, City);

    public CancellationRequestDto ToRequest(CancellationKindDto kind) =>
        new(kind, ToAddress(), string.IsNullOrWhiteSpace(CustomerNumber) ? null : CustomerNumber);

    /// <summary>The sender to keep in the settings: <c>null</c> when every field is empty.</summary>
    public PostalAddressDto? ToSetting() =>
        string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Street) && string.IsNullOrWhiteSpace(PostalCode) && string.IsNullOrWhiteSpace(City)
            ? null
            : ToAddress();

    /// <summary>Id of the input of a field (the page's, with <paramref name="prefix"/>).</summary>
    public static string FieldId(string prefix, LetterFieldDto field) => $"{prefix}-{field switch
    {
        LetterFieldDto.SenderName => "name",
        LetterFieldDto.SenderStreet => "street",
        LetterFieldDto.SenderPostalCode => "plz",
        _ => "city",
    }}";

    /// <summary>The resource key of a field's label.</summary>
    public static string LabelKey(LetterFieldDto field) => field switch
    {
        LetterFieldDto.SenderName => "KdName",
        LetterFieldDto.SenderStreet => "KdStreet",
        LetterFieldDto.SenderPostalCode => "KdPostalCode",
        _ => "KdCity",
    };

    /// <summary>The first missing field in the order of the form, or <c>null</c> when none is missing.</summary>
    public static LetterFieldDto? FirstMissing(IReadOnlyList<LetterFieldDto> missing)
    {
        ArgumentNullException.ThrowIfNull(missing);
        return missing.Count == 0 ? null : missing.Min();
    }
}
