using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Contracts.Cancellation;

/// <summary>
/// What the dialog "Kündigung vorbereiten" sends for the preview and for the PDF: the kind of letter and the sender as it
/// stands in the dialog (it may differ from the settings). The body of the request, so the address is in no URL.
/// </summary>
/// <param name="Sender">Name and address of the sender; fields may be empty, the answer then names what is missing.</param>
/// <param name="CustomerNumber">The customer number at the provider; <c>null</c> or empty when none.</param>
public sealed record CancellationRequestDto(CancellationKindDto Kind, PostalAddressDto Sender, string? CustomerNumber)
{
    /// <summary>Hides the address and the customer number from any log or exception text.</summary>
    public override string ToString() => nameof(CancellationRequestDto);
}
