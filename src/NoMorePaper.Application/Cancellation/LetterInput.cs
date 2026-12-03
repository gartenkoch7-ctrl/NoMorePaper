using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Cancellation;

/// <summary>What a letter is made of.</summary>
/// <param name="Sender">The sender, as typed in the dialog or kept in the settings; <c>null</c> while none is set.</param>
/// <param name="Provider">The provider's name.</param>
/// <param name="ContractNumber">The contract number, if known.</param>
/// <param name="CancelOn">For the ordinary cancellation: the last day of the contract after it; <c>null</c> when unknown (the letter then says "zum nächstmöglichen Zeitpunkt").</param>
/// <param name="PriceIncreaseFrom">For the special cancellation: first day of the new prices, if known.</param>
/// <param name="LetterDate">The date on the letter.</param>
public sealed record LetterInput(
    SenderProfile? Sender,
    string Provider,
    string? ContractNumber,
    Commodity Commodity,
    DateOnly? CancelOn,
    DateOnly? PriceIncreaseFrom,
    DateOnly LetterDate)
{
    public override string ToString() => nameof(LetterInput);
}
