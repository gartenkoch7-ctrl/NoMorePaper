using NoMorePaper.Application.Cancellation;
using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Server.Cancellation;

/// <summary>Maps the cancellation and address DTOs to the Application types and back.</summary>
internal static class CancellationMapping
{
    /// <returns>The sender and kind of a request; <c>null</c> when the kind is unknown or a part of the address is missing.</returns>
    public static (CancellationKind Kind, SenderProfile Sender)? ToDomain(this CancellationRequestDto request)
    {
        if (!Enum.IsDefined(request.Kind) || request.Sender is not { } sender || !sender.IsComplete())
        {
            return null;
        }

        return ((CancellationKind)(int)request.Kind, new SenderProfile(sender.ToDomain(), request.CustomerNumber));
    }

    public static CancellationPreviewDto ToPreviewDto(this CancellationLetter letter) =>
        new(letter.Text, [.. letter.Missing.Select(field => (LetterFieldDto)(int)field)], letter.PriceNoticeFrom);

    public static AccountAddressesDto ToDto(this AccountAddresses addresses) =>
        new(addresses.Sender?.ToDto(), addresses.SupplyPoint?.ToDto());

    public static AccountAddresses? ToDomain(this AccountAddressesDto dto) =>
        dto is { Sender: var sender, SupplyPoint: var supply } && (sender is null || sender.IsComplete()) && (supply is null || supply.IsComplete())
            ? new AccountAddresses(sender?.ToDomain(), supply?.ToDomain())
            : null;

    private static PostalAddressDto ToDto(this PostalAddress address) => new(address.Name, address.Street, address.PostalCode, address.City);

    private static PostalAddress ToDomain(this PostalAddressDto dto) => new(dto.Name, dto.Street, dto.PostalCode, dto.City);

    // The strict reader leaves a property the body did not name as null; an empty string is a value ("not filled in yet").
    private static bool IsComplete(this PostalAddressDto dto) => dto.Name is not null && dto.Street is not null && dto.PostalCode is not null && dto.City is not null;
}
